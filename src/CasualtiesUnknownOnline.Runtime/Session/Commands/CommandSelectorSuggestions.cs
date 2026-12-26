using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Bracket-aware selector completion. The console's completion engine replaces
/// the full current token, so every returned suggestion is a full selector
/// prefix (for example <c>@a[type=player</c>) rather than a bare key/value.
/// </summary>
internal sealed class CommandSelectorSuggestions(Func<IReadOnlyList<CommandSelectorResolver.Target>> players)
{
	private static readonly CommandSuggestion[] BaseSelectors =
	[
		new("@a", CommandSuggestionHint.SelectorAllPlayers),
		new("@p", CommandSuggestionHint.SelectorNearestPlayer),
		new("@s", CommandSuggestionHint.SelectorSelf),
		new("@e", CommandSuggestionHint.SelectorAllEntities),
		new("@r", CommandSuggestionHint.SelectorRandomPlayer),
	];

	private static readonly string[] FilterKeys = ["type", "kind", "name", "id", "distance", "limit", "sort"];

	internal static bool IsBase(CommandSuggestion row) => BaseSelectors.Contains(row);

	internal static CommandSuggestion Open(string selector) =>
		new(selector + "[", CommandSuggestionHint.SelectorOpen, true) { ResetCycle = true, DisplayText = "[" };

	public IReadOnlyList<CommandSuggestion> Suggest(string prefix)
	{
		if (prefix.Length == 0 || prefix[0] != '@')
		{
			var names = SuggestPlayers("", prefix, "", "");
			return prefix.Length == 0 ? [.. BaseSelectors, .. names] : names;
		}

		var open = prefix.IndexOf('[');
		if (open < 0)
		{
			if (prefix.Length == 2 && BaseSelectors.FirstOrDefault(s => s.Text.Equals(prefix, StringComparison.OrdinalIgnoreCase)) is { } exact)
			{
				return [Open(prefix), exact];
			}
			return [.. BaseSelectors.Where(s => s.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))];
		}

		if (open != 2 || !BaseSelectors.Any(s => prefix.StartsWith(s.Text, StringComparison.OrdinalIgnoreCase)))
		{
			return [];
		}

		var inner = prefix.Substring(open + 1);
		if (!CommandSelectorFilterParser.TryRead(inner, true, out var previous, out var start))
		{
			return [];
		}

		var segment = inner.Substring(start).TrimStart();
		var equals = segment.IndexOf('=');
		if (equals < 0)
		{
			return SuggestKeys(prefix.Substring(0, prefix.Length - segment.Length), prefix, previous);
		}

		var key = segment.Substring(0, equals).Trim().ToLowerInvariant();
		if (previous.Has(key))
		{
			return [];
		}

		var value = segment.Substring(equals + 1).TrimStart();
		var beforeValue = prefix.Substring(0, prefix.Length - value.Length);
		var result = key is "name" or "id" ? SuggestPlayers(beforeValue, value, key, prefix.Substring(0, prefix.Length - segment.Length)) : SuggestValues(beforeValue, prefix, key);
		if (result.Count == 0 && CommandSelectorFilterParser.TryParse(inner, out var filter))
		{
			result.Add(new CommandSuggestion(prefix + "]", CommandSuggestionHint.SelectorClose, true) { ResetCycle = true, DisplayText = "]" });
			if (FilterKeys.Any(k => !filter.Has(k)))
			{
				result.Add(new CommandSuggestion(prefix + ",", CommandSuggestionHint.SelectorNext, true) { ResetCycle = true, DisplayText = "," });
			}
		}

		return result;
	}

	private static IReadOnlyList<CommandSuggestion> SuggestKeys(string basePrefix, string prefix, CommandSelectorFilter previous)
	{
		var result = new List<CommandSuggestion>();
		foreach (var key in FilterKeys)
		{
			var candidate = basePrefix + key + "=";
			if (!previous.Has(key) && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(candidate, CommandSuggestionHint.FilterBy, true, key) { ResetCycle = true, DisplayText = key + "=" });
			}
		}

		return result;
	}

	private static List<CommandSuggestion> SuggestValues(string basePrefix, string prefix, string key)
	{
		var values = key switch
		{
			"type" => ["player", BuiltInResourceLocationSource.PlayerAddress],
			"kind" => CommandSelectorFilter.Kinds,
			"sort" => ["nearest", "furthest", "random", "arbitrary"],
			"limit" => ["1"],
			_ => [],
		};

		var result = new List<CommandSuggestion>();
		foreach (var candidateValue in values)
		{
			var candidate = basePrefix + candidateValue;
			if (candidate.Length > prefix.Length && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(candidate, CommandSuggestionHint.FilterValue, true, key, candidateValue) { ResetCycle = true, DisplayText = candidateValue });
			}
		}

		return result;
	}

	private List<CommandSuggestion> SuggestPlayers(string beforeValue, string value, string key, string beforeKey) =>
		CommandSuggestions.Players(players().Select(p => (p.SteamId, p.DisplayName)), value, key, beforeKey, beforeValue);
}
