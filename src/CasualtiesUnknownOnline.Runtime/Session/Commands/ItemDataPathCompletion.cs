using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Offers one path segment at a time, with indices taken from the recorded list, not its schema.</summary>
internal static class ItemDataPathCompletion
{
	internal static IReadOnlyList<CommandSuggestion> Suggest(SnbtValue document, string text, bool removeOnly, ItemStateShape? schema = null)
	{
		var result = new List<CommandSuggestion>();
		Children(document, "", schema);
		return result;

		void Children(SnbtValue node, string parent, ItemStateShape? shape, int? untypedStart = null)
		{
			if (node is SnbtCompound compound)
			{
				var prefix = parent.Length == 0 ? "" : parent + ".";
				var quoted = text.Length > prefix.Length && text[prefix.Length] is '\'' or '"';
				var end = prefix.Length;
				var typed = string.Empty;
				var closed = quoted && SnbtText.TryReadQuoted(text, ref end, out typed, out _);
				foreach (var entry in compound.Entries)
				{
					// Retain the spelling of a completed parent, including valid SNBT escapes.
					var key = closed && typed == entry.Key ? text.Substring(prefix.Length, end - prefix.Length)
						: quoted ? SnbtWriter.Quote(entry.Key, text[prefix.Length])
						: entry.Key.IndexOf('.') >= 0 || SnbtWriter.KeyNeedsQuotes(entry.Key) ? SnbtWriter.Quote(entry.Key, '"')
						: entry.Key;
					// A component name can contain dots. Allow typing its bare prefix, but quote it on insertion.
					var bareMatch = !quoted && key != entry.Key && (prefix + entry.Key).StartsWith(text, StringComparison.OrdinalIgnoreCase);
					var field = (shape as ItemStateCompoundShape)?.Keys.FirstOrDefault(k => k.Name == entry.Key);
					Visit(entry.Value, prefix + key, untypedStart ?? prefix.Length, field?.Shape, field: field, matched: untypedStart.HasValue || bareMatch);
				}
			}
			else if (node is SnbtList list)
			{
				if (text.StartsWith(parent + ".", StringComparison.OrdinalIgnoreCase))
				{
					parent += "."; // NbtPathParser accepts both Keys[0] and Keys.[0].
				}

				var negative = text.StartsWith(parent + "[-", StringComparison.OrdinalIgnoreCase);
				for (var i = 0; i < list.Items.Count; i++)
				{
					var index = negative ? i - list.Items.Count : i;
					Visit(list.Items[i], parent + "[" + index.ToString(CultureInfo.InvariantCulture) + "]", untypedStart ?? parent.Length,
						(shape as ItemStateListShape)?.Element, element: true, matched: untypedStart.HasValue);
				}
			}
		}

		void Visit(SnbtValue value, string path, int labelStart, ItemStateShape? shape, bool element = false, ItemStateKeyShape? field = null, bool matched = false)
		{
			// The adapter requires every named field on write. Only a list element can be removed.
			matched |= path.StartsWith(text, StringComparison.OrdinalIgnoreCase);
			if (matched && path != text && (!removeOnly || element))
			{
				var hint = field is null ? null : SnbtCompletion.KeyFragment(path, field).HintKey;
				result.Add(new CommandSuggestion(path, hint is null ? CommandSuggestionHint.None : CommandSuggestionHint.KeyedText,
					Verbatim: true, Args: hint is null ? [] : [hint])
				{
					DisplayText = path.Substring(labelStart),
					ResetCycle = true,
					IsDataPath = true,
				});
			}
			else if (text.StartsWith(path, StringComparison.OrdinalIgnoreCase))
			{
				Children(value, path, shape);
			}
			else if (removeOnly && matched)
			{
				// Remove can skip several untyped keys. Keep them visible to distinguish lists with the same index.
				Children(value, path, shape, labelStart);
			}
		}
	}
}
