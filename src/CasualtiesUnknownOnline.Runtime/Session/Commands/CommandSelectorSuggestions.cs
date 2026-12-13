using System;
using System.Collections.Generic;
using System.Linq;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Bracket-aware selector completion. The console's completion engine replaces
/// the full current token, so every returned suggestion is a full selector
/// prefix (for example <c>@a[type=player</c>) rather than a bare key/value.
/// </summary>
internal static class CommandSelectorSuggestions
{
	private static readonly CommandSuggestion[] BaseSelectors =
	[
		new("@a", CommandSuggestionHint.SelectorAllPlayers),
		new("@p", CommandSuggestionHint.SelectorNearestPlayer),
		new("@s", CommandSuggestionHint.SelectorSelf),
		new("@e", CommandSuggestionHint.SelectorAllEntities),
		new("@r", CommandSuggestionHint.SelectorRandomPlayer),
	];

	private static readonly string[] FilterKeys = ["type", "name", "distance", "limit", "sort"];

	public static IReadOnlyList<CommandSuggestion> Suggest(string prefix)
	{
		// An EMPTY prefix is the state a player is in the instant they type the space after the verb, and it asks for the choices:
		// returning nothing there is what made the suggestion list vanish exactly when it became useful (the reported "I typed a command and saw
		// no completion suggestion"). Anything else that does not begin with '@' is not a selector being typed.
		if (prefix.Length == 0)
		{
			return BaseSelectors;
		}

		if (prefix[0] != '@')
		{
			return [];
		}

		var open = prefix.IndexOf('[');
		if (open < 0)
		{
			return [.. BaseSelectors.Where(s => s.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))];
		}

		if (open != 2 || prefix.IndexOf(']') >= 0 || !BaseSelectors.Any(s => prefix.StartsWith(s.Text, StringComparison.OrdinalIgnoreCase)))
		{
			return [];
		}

		var inner = prefix.Substring(open + 1);
		var start = inner.LastIndexOf(',') + 1;
		var segment = inner.Substring(start).TrimStart();
		var basePrefix = prefix.Substring(0, prefix.Length - segment.Length);
		var previous = inner.Substring(0, start);
		if (!CommandSelectorFilterParser.TryParse(previous, out _))
		{
			return [];
		}

		var equals = segment.IndexOf('=');
		if (equals < 0)
		{
			return SuggestKeys(basePrefix, prefix, previous);
		}

		var key = segment.Substring(0, equals).Trim().ToLowerInvariant();
		var value = segment.Substring(equals + 1);
		var result = SuggestValues(basePrefix, prefix, key);
		if (value.Trim().Length > 0 && CommandSelectorFilterParser.TryParse(inner, out _)
			&& (key != "type" || value is "player" or "cu:player"))
		{
			result.Insert(0, new CommandSuggestion(prefix + "]", Verbatim: true) { ResetCycle = true, DisplayText = "]" });
			result.Add(new CommandSuggestion(prefix + ",", Verbatim: true) { ResetCycle = true, DisplayText = "," });
		}

		return result;
	}

	private static IReadOnlyList<CommandSuggestion> SuggestKeys(string basePrefix, string prefix, string previous)
	{
		var result = new List<CommandSuggestion>();
		var used = previous.Split(',').Select(pair => pair.Split('=')[0].Trim()).ToArray();
		foreach (var key in FilterKeys)
		{
			var candidate = basePrefix + key + "=";
			if (!used.Contains(key, StringComparer.OrdinalIgnoreCase) && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(candidate, CommandSuggestionHint.FilterBy, true, key) { ResetCycle = true, DisplayText = key + "=" });
			}
		}

		return result;
	}

	private static List<CommandSuggestion> SuggestValues(string basePrefix, string prefix, string key)
	{
		string[] values = key switch
		{
			"type" => ["player", "cu:player"],
			"sort" => ["nearest", "furthest", "random", "arbitrary"],
			"limit" => ["1"],
			_ => [],
		};

		var result = new List<CommandSuggestion>();
		foreach (var candidateValue in values)
		{
			var candidate = basePrefix + key + "=" + candidateValue;
			if (candidate.Length > prefix.Length && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(candidate, CommandSuggestionHint.FilterValue, true, key, candidateValue) { ResetCycle = true, DisplayText = candidateValue });
			}
		}

		return result;
	}
}
