using System;
using System.Collections.Generic;
using System.Globalization;

namespace CasualtiesUnknownOnline.Runtime.Data;

/// <summary>
/// Reads and writes the path text. A path is one command token: <c>Keys[0].Field</c>,
/// <c>Components.Type.field</c>, <c>"A key"[1]</c>. A dot before an index is accepted
/// (<c>Keys.[0]</c>) and the canonical text omits it.
/// </summary>
public static class NbtPathParser
{
	internal enum SyntaxIssue
	{
		LeadingIndex,
		Key,
		EmptyKey,
		QuotedKey,
		TrailingDot,
		Separator,
		Wildcard,
		Filter,
		Index,
		ClosingBracket,
		IndexRange,
	}

	/// <summary>Position is one-based in the path token; Text is the non-UI diagnostic.</summary>
	internal sealed record SyntaxError(SyntaxIssue Issue, int Position, string Text);

	/// <summary>Parses one path; an empty text is the root path.</summary>
	public static bool TryParse(string text, out NbtPath path, out string? error)
	{
		var parsed = TryParseDetailed(text, out path, out var issue);
		error = issue?.Text;
		return parsed;
	}

	internal static bool TryParseDetailed(string text, out NbtPath path, out SyntaxError? error)
	{
		path = NbtPath.Root;
		error = null;
		if (string.IsNullOrWhiteSpace(text))
		{
			return true;
		}

		var index = 0;
		var segments = new List<NbtPathSegment>();
		while (index < text.Length)
		{
			if (text[index] == '[')
			{
				if (segments.Count == 0)
				{
					error = new(SyntaxIssue.LeadingIndex, index + 1, "a path starts with a key, not an index");
					return false;
				}

				if (!TryReadIndex(text, ref index, out var parsed, out error))
				{
					return false;
				}

				segments.Add(parsed);
			}
			else
			{
				if (!TryReadKey(text, ref index, out var key, out error))
				{
					return false;
				}

				segments.Add(new NbtPathKey(key));
			}

			if (index >= text.Length)
			{
				break;
			}

			if (text[index] == '.')
			{
				index++;
				if (index >= text.Length)
				{
					error = new(SyntaxIssue.TrailingDot, index, "the path ends with a dot");
					return false;
				}

				continue;
			}

			if (text[index] == '[')
			{
				continue;
			}

			error = new(SyntaxIssue.Separator, index + 1, $"at {index + 1}: expected '.', '[' or the end of the path, found '{text[index]}'");
			return false;
		}

		path = new NbtPath(segments);
		return true;
	}

	private static bool TryReadKey(string text, ref int index, out string key, out SyntaxError? error)
	{
		key = "";
		error = null;
		var start = index;
		if (text[index] is '"' or '\'')
		{
			if (!SnbtText.TryReadQuoted(text, ref index, out key, out var reason))
			{
				error = new(SyntaxIssue.QuotedKey, index + 1, reason!);
				return false;
			}

			if (key.Length == 0)
			{
				error = new(SyntaxIssue.EmptyKey, start + 1, "an empty key is not accepted");
				return false;
			}

			return true;
		}

		while (index < text.Length && IsBareChar(text[index]))
		{
			index++;
		}

		if (index == start)
		{
			error = new(SyntaxIssue.Key, index + 1, $"at {index + 1}: expected a key, found '{text[index]}'");
			return false;
		}

		key = text.Substring(start, index - start);
		return true;
	}

	private static bool TryReadIndex(string text, ref int index, out NbtPathSegment segment, out SyntaxError? error)
	{
		segment = new NbtPathIndex(0);
		error = null;
		index++; // '['
		var start = index;
		var hasSign = index < text.Length && text[index] == '-';
		if (hasSign)
		{
			index++;
		}

		while (index < text.Length && char.IsDigit(text[index]))
		{
			index++;
		}

		if (index == start || (hasSign && index == start + 1))
		{
			if (!hasSign && index < text.Length && text[index] == ']')
			{
				error = new(SyntaxIssue.Wildcard, index + 1, "the wildcard '[]' is not part of this path language — name one index, e.g. <list>[0]");
				return false;
			}

			if (!hasSign && index < text.Length && text[index] == '{')
			{
				error = new(SyntaxIssue.Filter, index + 1, "a filter '[...]' is not part of this path language — name one index, e.g. <list>[0]");
				return false;
			}

			error = new(SyntaxIssue.Index, index + 1, "a list index is a whole number, e.g. <list>[0]");
			return false;
		}

		if (index >= text.Length || text[index] != ']')
		{
			error = new(SyntaxIssue.ClosingBracket, index + 1, $"at {index + 1}: expected ']' after a list index");
			return false;
		}

		if (!int.TryParse(text.AsSpan(start, index - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
		{
			error = new(SyntaxIssue.IndexRange, start + 1, $"at {start + 1}: the list index is out of range");
			return false;
		}

		index++;
		segment = new NbtPathIndex(parsed);
		return true;
	}

	private static bool IsBareChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '+';
}
