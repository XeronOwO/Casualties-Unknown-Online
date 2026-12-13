using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>Compute the replacement against the original line, never against the last preview.</summary>
internal readonly record struct ConsoleCompletionEdit(string Text, int Cursor)
{
	internal static ConsoleCompletionEdit For(string text, int cursor, CommandSuggestion suggestion)
	{
		var partial = CommandLineTokenizer.CurrentToken(text.Substring(0, cursor));
		var candidate = suggestion.Text;
		var replacement = suggestion.Verbatim ? candidate
			: partial.Text.StartsWith("/", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(text.Substring(0, partial.Start))
				? candidate.StartsWith("/", StringComparison.Ordinal) ? candidate : "/" + candidate
				: CommandLineTokenizer.QuoteIfNeeded(candidate);

		var end = cursor;
		if (cursor < text.Length)
		{
			var token = CommandLineTokenizer.TokenAtCursor(text, cursor);
			end = token.Start + token.Length;
			if (token.Text.IndexOf('{') >= 0 || token.Text.StartsWith("@", StringComparison.Ordinal))
			{
				var separators = partial.Text.IndexOf('{') < 0 ? "{}[],=" : "{}[],:=";
				end = FragmentEnd(text, token.Start, cursor, end, separators, replacement);
			}
			else if (suggestion.IsDataPath)
			{
				// A path step can replace an existing index or child, but not its descendants.
				var start = cursor;
				if (candidate.StartsWith(partial.Text, StringComparison.OrdinalIgnoreCase) && candidate.Length > partial.Length
					&& candidate[partial.Length] == text[cursor] && text[cursor] is '[' or '.')
				{
					start++;
				}

				end = FragmentEnd(text, token.Start, start, end, "[].", replacement);
			}
		}

		return new ConsoleCompletionEdit(text.Substring(0, partial.Start) + replacement + text.Substring(end), partial.Start + replacement.Length);
	}

	// Scan from the start so spaces and punctuation inside a quoted value do not split it.
	private static int FragmentEnd(string text, int start, int cursor, int end, string separators, string replacement)
	{
		var quote = '\0';
		for (var i = start; i < end; i++)
		{
			var c = text[i];
			if (c == '\\')
			{
				i++;
			}
			else if (quote != '\0')
			{
				if (c == quote)
				{
					quote = '\0';
				}
			}
			else if (c is '"' or '\'')
			{
				quote = c;
			}
			else if (i >= cursor && (char.IsWhiteSpace(c) || separators.IndexOf(c) >= 0))
			{
				return replacement.Length > 0 && replacement[replacement.Length - 1] == c ? i + 1 : i;
			}
		}

		return end;
	}
}
