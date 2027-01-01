using CasualtiesUnknownOnline.GameState.Domains.World;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>The issuer owns the pointer. The host only receives ordinary, exact coordinates.</summary>
internal sealed class WorldCommandCompletion(
	IWorldCommandView? view,
	ICommandBlockAccess? blocks,
	IWorldSummon? anchors = null,
	INativeGameplay? gameplay = null)
{
	internal bool ExpandPositions(ConsoleCommandTree? path, ref IReadOnlyList<string> tokens)
	{
		if (path is null)
		{
			return true;
		}
		for (var i = 0; i < path.Nodes.Count; i++)
		{
			var node = path.Nodes[i];
			if (node.Kind != CommandArgumentKind.WorldPosition)
			{
				continue;
			}
			var index = i + 1;
			if (index == tokens.Count && node.IsOptional && index == path.Nodes.Count)
			{
				tokens = [.. tokens, "cursor"];
			}
			if (index >= tokens.Count || tokens[index].ToLowerInvariant() is not ("cursor" or "player" or "random"))
			{
				continue;
			}
			if (!Resolve(tokens[index].ToLowerInvariant(), out var point))
			{
				return false;
			}
			var expanded = tokens.ToArray();
			expanded[index] = NativeGameplayPolicy.Coordinates(point);
			tokens = expanded;
		}
		return true;
	}

	internal bool ExpandCursor(string command, ref IReadOnlyList<string> tokens)
	{
		var index = NativeGameplayPolicy.PositionIndex(command);
		if (index != 0)
		{
			if (tokens.Count == index && command is ("spawn" or "spawncategory" or "place"))
			{
				tokens = [.. tokens, "cursor"];
			}

			if (tokens.Count > index && tokens[index] is "cursor" or "random" or "player")
			{
				if (!Resolve(tokens[index], out var position))
				{
					return false;
				}

				var expanded = tokens.ToArray();
				expanded[index] = NativeGameplayPolicy.Coordinates(position);
				tokens = expanded;
			}

			return true;
		}

		if (command == "tp" && tokens.Count == 2 && tokens[1] is "player" or "random")
		{
			if (!Resolve(tokens[1], out var destination))
			{
				return false;
			}

			tokens = [tokens[0], WorldCoordinates.Exact(destination.X), WorldCoordinates.Exact(destination.Y)];
			return true;
		}

		if (command != "tp" || tokens.Count is not (2 or 3)
			|| !tokens[^1].Equals("cursor", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}

		if (view is null || !view.TryRead(out _, out _, out var cursor) || cursor is not { } point)
		{
			return false;
		}

		var x = WorldCoordinates.Exact(point.X);
		var y = WorldCoordinates.Exact(point.Y);
		tokens = tokens.Count == 2 ? [tokens[0], x, y] : [tokens[0], tokens[1], x, y];
		return true;
	}

	private bool Resolve(string token, out Protocol.NetVector2 point)
	{
		point = default;
		if (token == "random")
		{
			if (anchors is null || !anchors.TryResolveAnchor(WorldSummonAnchor.Random, out var x, out var y, out _))
			{
				return false;
			}

			point = new(x, y);
			return true;
		}

		if (view is null || !view.TryRead(out _, out var local, out var cursor) || (token == "cursor" && cursor is null))
		{
			return false;
		}

		point = token == "player" ? local : cursor!.Value;
		return true;
	}

	internal IReadOnlyList<CommandSuggestion>? Native(string name, int index, IReadOnlyList<CommandLineTokenizer.Token> tokens,
		CommandLineTokenizer.Token current, CommandSelectorSuggestions selectors)
	{
		if (NativeGameplayPolicy.PositionIndex(name) == index)
		{
			return Words(["cursor", "player", "random"]);
		}

		if (name == "applylayermodifier")
		{
			if (index == 2)
			{
				return Words(["true", "false"]);
			}
			if (index != 1 || gameplay is null)
			{
				return [];
			}
			var suggestions = new List<CommandSuggestion>();
			for (var i = 0; i < LayerModifierChange.Count; i++)
			{
				var id = i.ToString(CultureInfo.InvariantCulture);
				var title = gameplay.ModifierTitle(i);
				if (id.StartsWith(current.CompletionValue, StringComparison.Ordinal)
					|| title.Contains(current.CompletionValue, StringComparison.OrdinalIgnoreCase))
				{
					suggestions.Add(new CommandSuggestion(id) { DisplayText = $"{id}  {title}" });
				}
			}
			return suggestions;
		}

		if (index == 1 && name == "timescale")
		{
			return Words(["1", "5", "20"]);
		}

		if (name == "spawncategory" && index == 1)
		{
			return Words(gameplay?.ArgumentWords(name, 0) ?? []);
		}

		if (name is not ("addxp" or "amputate" or "reattach" or "setbodyfield" or "setlimbfield"))
		{
			return null;
		}

		// Optional targets shift the game's own zero-based completion slots by one.
		var first = name == "addxp" ? ["str", "res", "int"] : gameplay?.ArgumentWords(name, 0) ?? [];
		if (index == 1)
		{
			return [.. Words(first), .. selectors.Suggest(current.Text)];
		}

		var offset = first.Contains(tokens[1].Text) ? 1 : 2;
		return index == offset ? Words(first) : Words(gameplay?.ArgumentWords(name, index - offset) ?? []);

		IReadOnlyList<CommandSuggestion> Words(IReadOnlyList<string> values) =>
			[.. values.Where(value => value.StartsWith(current.CompletionValue, StringComparison.OrdinalIgnoreCase))
				.Select(value => new CommandSuggestion(value))];
	}

	internal IReadOnlyList<CommandSuggestion> Travel(int index, string prefix, CommandSelectorSuggestions selectors)
	{
		if (index > 2)
		{
			return [];
		}

		var suggestions = new List<CommandSuggestion>();
		if (prefix.Length == 0 && TryPair() is { } pair)
		{
			suggestions.Add(pair);
		}

		if ("cursor".StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
		{
			suggestions.Add(new CommandSuggestion("cursor", CommandSuggestionHint.PointerDestination));
		}

		foreach (var suggestion in selectors.Suggest(prefix))
		{
			suggestions.Add(suggestion.Text.Equals("cursor", StringComparison.OrdinalIgnoreCase) || suggestion.Text is "player" or "random"
				? suggestion with { Text = $"\"{suggestion.Text}\"", Verbatim = true }
				: suggestion);
		}

		return suggestions;
	}

	internal IReadOnlyList<CommandSuggestion> Blocks(int pairs, int index, string prefix, IResourceLocationCatalog catalog)
	{
		if (index <= pairs * 2)
		{
			return index % 2 == 1 && prefix.Length == 0 && TryPair() is { } pair ? [pair] : [];
		}

		if (index == (pairs == 3 ? 7 : 2 * pairs + 2))
		{
			return [.. BlockEditPlan.Modes(pairs).Where(mode => mode.StartsWith(prefix, StringComparison.Ordinal))
				.Select(mode => new CommandSuggestion(mode))];
		}

		if (pairs == 3 || index != pairs * 2 + 1 || blocks is null)
		{
			return [];
		}

		var entries = blocks.Entries;
		var matches = catalog is ResourceLocationCatalog matcher
			? matcher.SuggestFrom(prefix, entries)
			: entries.Where(entry => entry.Id.ToString().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				|| entry.Id.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
		return [.. matches.Select(entry => new CommandSuggestion(entry.Id.ToString(),
			CommandSuggestionHint.ResourceLocation, Args: [entry.Kind, entry.DisplayName]))];
	}

	private CommandSuggestion? TryPair()
	{
		if (view is null || !view.TryRead(out _, out _, out var cursor) || cursor is not { } point)
		{
			return null;
		}

		return new CommandSuggestion(WorldCoordinates.CellText(point), CommandSuggestionHint.PointerCell, Verbatim: true)
		{
			ResetCycle = true,
		};
	}
}
