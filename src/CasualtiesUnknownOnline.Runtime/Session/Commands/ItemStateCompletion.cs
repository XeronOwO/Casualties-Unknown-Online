using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using static CasualtiesUnknownOnline.Runtime.Session.Commands.ItemDataVerbParser;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Completes the item grammar against the named prefab or the recorded state of one item.</summary>
internal sealed class ItemStateCompletion(
	IKernelItemFacts items,
	IItemStateLanguage language,
	ItemDataTargets targets,
	ModContentResourceLocationSource modContent)
{
	private readonly IKernelItemFacts _items = items;
	private readonly IItemStateLanguage _language = language;
	private readonly ItemDataTargets _targets = targets;

	internal bool TrySuggest(
		string command,
		IReadOnlyList<CommandLineTokenizer.Token> tokens,
		CommandLineTokenizer.Token current,
		out IReadOnlyList<CommandSuggestion> suggestions)
	{
		var at = current.Length == 0 ? tokens.Count : tokens.Count - 1;
		suggestions = command.ToLowerInvariant() switch
		{
			"give" => Give(tokens, at, current.Unquoted),
			"summon" => Summon(tokens, at, current.Unquoted),
			"data" when at >= 2 => Data(tokens, at, current.Text),
			_ => [],
		};
		return suggestions.Count > 0;
	}

	// Give attaches the state to the id. Summon accepts it only as a separate argument, optionally after a position.
	private IReadOnlyList<CommandSuggestion> Give(IReadOnlyList<CommandLineTokenizer.Token> tokens, int at, string text)
	{
		var idIndex = tokens.Count > 1 && tokens[1].Unquoted.StartsWith("@", StringComparison.Ordinal) ? 2 : 1;
		if (at != idIndex || text.Length == 0)
		{
			return [];
		}

		var brace = text.IndexOf('{');
		var id = brace < 0 ? text : text.Substring(0, brace);
		return DefinitionSchema(id, give: true) is { } schema
			? State(brace < 0 ? "" : text.Substring(brace), schema.Root, id)
			: [];
	}

	private IReadOnlyList<CommandSuggestion> Summon(IReadOnlyList<CommandLineTokenizer.Token> tokens, int at, string text)
	{
		if (at is not (3 or 4) || !string.Equals(tokens[1].Unquoted, WorldSummonParser.ItemKeyword, StringComparison.OrdinalIgnoreCase)
			|| (at == 4 && !WorldSummonParser.TryParsePosition(tokens[3].Unquoted, out _, out _))
			|| (text.Length > 0 && text[0] != '{'))
		{
			return [];
		}

		return DefinitionSchema(tokens[2].Unquoted) is { } schema ? State(text, schema.Root) : [];
	}

	private ItemStateSchema? DefinitionSchema(string id, bool give = false) =>
		ItemDefinitionId.TryResolve(id, modContent, out var definitionId, give) ? _language.DescribeDefinitionSchema(definitionId) : null;

	private IReadOnlyList<CommandSuggestion> Data(IReadOnlyList<CommandLineTokenizer.Token> tokens, int at, string text)
	{
		var verb = tokens[1].Unquoted.ToLowerInvariant();
		if (verb != "get" && !IsWriteVerb(verb))
		{
			return [];
		}

		if (at == 2)
		{
			return [.. Words(text, ItemDataQueryParser.CursorKeyword, ItemDataQueryParser.SlotKeyword, ItemDataQueryParser.IdKeyword),
				.. CommandSelectorSuggestions.Suggest(text)];
		}

		// Parse the finished tokens only. The active token is either a target suffix, a path, an operation or a value.
		var args = new List<string>(at - 2);
		for (var i = 2; i < at; i++)
		{
			args.Add(tokens[i].Unquoted);
		}

		if (!ItemDataQueryParser.TryParseTarget(args, 0, out var target, out var next, out _))
		{
			return [];
		}

		if (target.Kind == ItemDataQueryKind.Bodies)
		{
			return args.Count == next ? Words(text, ItemDataQueryParser.SlotKeyword) : [];
		}

		if (Find(target, verb != "get") is not { } row)
		{
			return [];
		}

		if (verb == MergeOperation)
		{
			return args.Count == next && _language.DescribeSchema(row.Data) is { } schema ? State(text, schema.Root, mode: SnbtCompletion.Mode.Merge) : [];
		}

		if (!_language.TryDescribe(row.Data, out var document))
		{
			return [];
		}

		if (args.Count == next)
		{
			return ItemDataPathCompletion.Suggest(document, text, verb == RemoveOperation);
		}

		if (verb != ModifyOperation || !NbtPathParser.TryParse(args[next], out var path, out _) || path.IsRoot
			|| !SnbtTree.TryResolve(document, path, out var value, out _)
			|| ShapeAt(_language.DescribeSchema(row.Data)?.Root, path) is not { } shape)
		{
			return [];
		}

		return Modify(args, next + 1, text, shape, value);
	}

	private static IReadOnlyList<CommandSuggestion> Modify(IReadOnlyList<string> args, int next, string text, ItemStateShape shape, SnbtValue value)
	{
		if (args.Count == next)
		{
			return shape switch
			{
				ItemStateCompoundShape => Words(text, SetOperation, MergeOperation),
				ItemStateListShape => Words(text, SetOperation, AppendOperation, PrependOperation, InsertOperation),
				_ => Words(text, SetOperation),
			};
		}

		var operation = args[next++].ToLowerInvariant();
		if (operation == InsertOperation && value is SnbtList list)
		{
			if (args.Count == next)
			{
				return [.. Enumerable.Range(0, list.Items.Count + 1)
					.Select(i => i.ToString(CultureInfo.InvariantCulture))
					.Where(index => index.StartsWith(text, StringComparison.Ordinal))
					.Select(index => new CommandSuggestion(index))];
			}

			if (!int.TryParse(args[next++], NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) || index < 0 || index > list.Items.Count)
			{
				return [];
			}
		}

		if (args.Count != next)
		{
			return [];
		}

		return operation switch
		{
			SetOperation => State(text, shape, mode: SnbtCompletion.Mode.Replace),
			MergeOperation when shape is ItemStateCompoundShape => State(text, shape, mode: SnbtCompletion.Mode.Merge),
			AppendOperation or PrependOperation or InsertOperation when shape is ItemStateListShape target => State(text, target.Element, mode: SnbtCompletion.Mode.Replace),
			_ => [],
		};
	}

	private static IReadOnlyList<CommandSuggestion> Words(string text, params string[] words) =>
		[.. words.Where(word => word.StartsWith(text, StringComparison.OrdinalIgnoreCase)).Select(word => new CommandSuggestion(word))];

	private static ItemStateShape? ShapeAt(ItemStateShape? shape, NbtPath path)
	{
		foreach (var segment in path.Segments)
		{
			shape = segment switch
			{
				NbtPathKey key when shape is ItemStateCompoundShape compound =>
					compound.Keys.FirstOrDefault(candidate => string.Equals(candidate.Name, key.Key, StringComparison.Ordinal))?.Shape,
				NbtPathIndex when shape is ItemStateListShape list => list.Element,
				_ => null,
			};
		}

		return shape;
	}

	private ItemState? Find(ItemDataQuery target, bool write)
	{
		switch (target.Kind)
		{
			case ItemDataQueryKind.InstanceId:
				return _items.FindItem(target.InstanceId);
			case ItemDataQueryKind.Cursor:
				return _targets.TryResolveCursor(out var cursor, out _) ? _items.FindItem(cursor) : null;
			case ItemDataQueryKind.Slot when write:
				return _targets.TryResolveWrite(target, [.. _items.QueryItems().Values], out var id, out _) ? _items.FindItem(id) : null;
			case ItemDataQueryKind.Slot:
				var owners = _targets.ResolveOwners(target.Selector, out _);
				return owners.Count == 1 ? ItemDataTargets.SlotItem([.. _items.QueryItems().Values], owners[0], target.Slot) : null;
			default:
				return null;
		}
	}

	private static IReadOnlyList<CommandSuggestion> State(string text, ItemStateShape shape, string id = "", SnbtCompletion.Mode mode = SnbtCompletion.Mode.Overlay)
	{
		if (!SnbtCompletion.TryFragments(text, shape, out var prefix, out var fragments, mode))
		{
			return [];
		}

		var hint = text.Length == 0 && shape is ItemStateCompoundShape ? CommandSuggestionHint.ItemState : CommandSuggestionHint.None;
		return [.. fragments.Where(fragment => mode != SnbtCompletion.Mode.Overlay || prefix.Length + fragment.Text.Length <= ItemStateText.MaxLength)
			.Select(fragment => new CommandSuggestion(id + prefix + fragment.Text, hint, Verbatim: InsertVerbatim(fragment.Text))
			{
				DisplayText = fragment.Text,
				ResetCycle = true,
			})];

		// Only a standalone string loses its outer quotes to the command tokenizer. Preserve the SNBT quotes
		// if the unquoted spelling would be a number, a boolean, or an invalid token (e.g. a namespaced id).
		bool InsertVerbatim(string fragment)
		{
			return shape is not ItemStateScalarShape { Kind: ItemStateValueKind.String }
				|| SnbtParser.TryParse(fragment.Substring(1, fragment.Length - 2), out var bare, out _) && bare is SnbtString;
		}
	}
}
