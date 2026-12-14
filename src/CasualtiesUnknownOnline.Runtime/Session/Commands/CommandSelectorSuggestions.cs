using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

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

	private static readonly string[] FilterKeys = ["type", "name", "distance", "limit", "sort"];

	public IReadOnlyList<CommandSuggestion> Suggest(string prefix)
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
		var result = key == "name" ? SuggestPlayers(beforeValue, value) : SuggestValues(beforeValue, prefix, key);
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
			var candidate = basePrefix + candidateValue;
			if (candidate.Length > prefix.Length && candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				result.Add(new CommandSuggestion(candidate, CommandSuggestionHint.FilterValue, true, key, candidateValue) { ResetCycle = true, DisplayText = candidateValue });
			}
		}

		return result;
	}

	private List<CommandSuggestion> SuggestPlayers(string beforeValue, string value)
	{
		var query = new CommandLineTokenizer.Token(value, 0, value.Length, value.Length > 0 && value[0] is '"' or '\'').CompletionValue;
		var result = new List<CommandSuggestion>();
		var targets = players();
		foreach (var player in targets)
		{
			var name = player.DisplayName?.Trim() ?? string.Empty;
			var id = player.SteamId.ToString(CultureInfo.InvariantCulture);
			var byName = name.Length > 0 && name.StartsWith(query, StringComparison.OrdinalIgnoreCase);
			var useName = byName && !CommandMemberTargets.TryParseSteamId(name, out _)
				&& !targets.Any(other => other.SteamId != player.SteamId && string.Equals(name, other.DisplayName?.Trim(), StringComparison.OrdinalIgnoreCase));
			if (!byName && !id.StartsWith(query, StringComparison.Ordinal))
			{
				continue;
			}

			var inserted = useName ? CommandLineTokenizer.Quote(name) : id;
			if (string.Equals(value, inserted, StringComparison.OrdinalIgnoreCase))
			{
				return [];
			}

			result.Add(new CommandSuggestion(beforeValue + inserted, useName ? CommandSuggestionHint.MemberName : CommandSuggestionHint.SteamId, true)
			{
				ResetCycle = true,
				DisplayText = useName ? name : name.Length == 0 || name == id ? id : $"{name} ({id})",
			});
		}

		return result;
	}
}
