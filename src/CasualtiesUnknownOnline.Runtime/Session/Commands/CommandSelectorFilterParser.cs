using System;
using System.Globalization;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Parses the body of a bracketed selector into <see cref="CommandSelectorFilter"/>.
/// Values may be quoted or unquoted; keys are case-insensitive.
/// </summary>
internal static class CommandSelectorFilterParser
{
	public static bool TryParse(string? text, out CommandSelectorFilter filter) =>
		TryRead(text ?? string.Empty, false, out filter, out _);

	// Execution consumes every pair. Completion leaves the pair under the caret unfinished.
	internal static bool TryRead(string text, bool completing, out CommandSelectorFilter filter, out int start)
	{
		filter = CommandSelectorFilter.None;
		start = 0;
		var quote = '\0';
		for (var i = 0; i < text.Length; i++)
		{
			var c = text[i];
			if (quote != '\0')
			{
				if (c == '\\')
				{
					i++;
				}
				else if (c == quote)
				{
					quote = '\0';
				}
				continue;
			}

			if (c is '"' or '\'')
			{
				quote = c;
			}
			else if (c is '[' or ']' or '{' or '}' or '(' or ')' or '\\')
			{
				return false;
			}
			else if (c == ',')
			{
				if (!TryApply(text.Substring(start, i - start), ref filter))
				{
					return false;
				}
				start = i + 1;
			}
		}

		return completing || string.IsNullOrWhiteSpace(text) || (quote == '\0' && TryApply(text.Substring(start), ref filter));
	}

	private static bool TryApply(string pair, ref CommandSelectorFilter filter)
	{
		var equals = pair.IndexOf('=');
		if (equals <= 0)
		{
			return false;
		}

		var key = pair.Substring(0, equals).Trim().ToLowerInvariant();
		var raw = pair.Substring(equals + 1).Trim();
		var value = CommandLineTokenizer.Unquote(raw);
		if (value.Length == 0 || filter.Has(key))
		{
			return false;
		}

		switch (key)
		{
			case "type" when CommandSelectorFilter.IsTypeMatch(value):
				filter = filter with { Type = value };
				return true;
			case "kind":
				var index = Array.FindIndex(CommandSelectorFilter.Kinds, kind => kind.Equals(value, StringComparison.OrdinalIgnoreCase));
				if (index < 0)
				{
					return false;
				}
				filter = filter with { Kind = index };
				return true;
			case "name":
				filter = filter with { Name = value };
				return true;
			case "id" when CommandMemberTargets.TryParseSteamId(value, out var id) && id != 0:
				filter = filter with { Id = id };
				return true;
			case "distance" when TryParseDistance(value, out var min, out var max):
				filter = filter with { DistanceMin = min, DistanceMax = max };
				return true;
			case "limit" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var limit) && limit > 0:
				filter = filter with { Limit = limit };
				return true;
			case "sort" when TryParseSort(value, out var sort):
				filter = filter with { Sort = sort };
				return true;
			default:
				return false;
		}
	}

	private static bool TryParseDistance(string value, out float? min, out float? max)
	{
		min = null;
		max = null;
		var range = value.Trim();
		var separator = range.IndexOf("..", StringComparison.Ordinal);
		if (separator < 0)
		{
			if (!TryBound(range, out var exact))
			{
				return false;
			}

			min = exact;
			max = exact;
			return true;
		}

		var minText = range.Substring(0, separator).Trim();
		var maxText = range.Substring(separator + 2).Trim();
		var lower = 0f;
		if ((minText.Length == 0 && maxText.Length == 0) || (minText.Length > 0 && !TryBound(minText, out lower)))
		{
			return false;
		}

		min = lower;
		if (maxText.Length == 0)
		{
			return true;
		}

		var valid = TryBound(maxText, out var upper) && upper >= lower;
		max = upper;
		return valid;
	}

	private static bool TryBound(string text, out float bound) =>
		float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out bound) && float.IsFinite(bound) && bound >= 0;

	private static bool TryParseSort(string value, out SelectorSort sort)
	{
		switch (value.ToLowerInvariant())
		{
			case "nearest":
				sort = SelectorSort.Nearest;
				return true;
			case "furthest":
				sort = SelectorSort.Furthest;
				return true;
			case "random":
				sort = SelectorSort.Random;
				return true;
			case "arbitrary":
				sort = SelectorSort.Arbitrary;
				return true;
			default:
				sort = SelectorSort.None;
				return false;
		}
	}
}
