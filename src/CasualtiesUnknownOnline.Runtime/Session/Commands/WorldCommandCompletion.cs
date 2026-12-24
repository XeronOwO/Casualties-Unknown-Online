using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>The issuer owns the pointer. The host only receives ordinary, exact coordinates.</summary>
internal sealed class WorldCommandCompletion(IWorldCommandView? view, ICommandBlockAccess? blocks)
{
	internal bool ExpandCursor(string command, ref IReadOnlyList<string> tokens)
	{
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
			suggestions.Add(suggestion.Text.Equals("cursor", StringComparison.OrdinalIgnoreCase)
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
