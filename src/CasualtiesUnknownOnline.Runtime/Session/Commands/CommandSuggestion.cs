using System;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// One completion candidate. The input session uses only <see cref="Text"/> for the insertion; a UI may show <see cref="Hint"/> beside it.
///
/// <para>
/// The hint is a TYPED fact (<see cref="CommandSuggestionHint"/>) plus its arguments, never a finished English sentence: the console is read by the
/// player whose client draws it, so this half must not decide the wording (user's report, 2026-10-25: the completion descriptions stayed English while
/// the client's language was Chinese).
/// </para>
/// </summary>
/// <param name="Text">The token text the session inserts.</param>
/// <param name="Hint">What the hint row means, resolved to text by the renderer's catalogue.</param>
/// <param name="Verbatim">
/// Insert <see cref="Text"/> as the whole token, without the console's own token quoting: an item state is already a command-line token (braced, with
/// its own quoted strings), and quoting it again would rewrite the operator's text and double its escapes.
/// </param>
/// <param name="Args">The hint's parts: a command name, a filter key, a rule name, a value.</param>
public sealed record CommandSuggestion(
	string Text,
	CommandSuggestionHint Hint = CommandSuggestionHint.None,
	bool Verbatim = false,
	params object?[] Args)
{
	/// <summary>
	/// The insertion ENDS this grammatical position (an opening brace, a key and its colon, a whole value), so the next keystroke must recompute the list instead of
	/// cycling the one the position used to have (user correction 2026-10-31: after the brace, Tab must complete the keys inside it, not walk the old ids again).
	/// </summary>
	public bool ResetCycle { get; init; }

	/// <summary>Short label for a structured edit. The editor still inserts the whole token.</summary>
	public string? DisplayText { get; init; }

	/// <summary>The selected session member, independent of the spelling inserted into the line.</summary>
	public ulong PlayerId { get; init; }

	internal string? PlayerName { get; init; }

	/// <summary>Keep resource paths and duplicate players' numbers visible in narrow rows.</summary>
	public string LabelWithin(float width, Func<string, float> measure)
	{
		var full = DisplayText ?? Text;
		if (Hint == CommandSuggestionHint.ResourceLocation && DisplayText is null && measure(full) > width
			&& ContentId.TryParse(full, out var id))
		{
			return FitAddress(id, width, measure);
		}

		if (PlayerId == 0 || PlayerName is not { Length: > 0 } name || measure(full) <= width)
		{
			return full;
		}

		var number = PlayerId.ToString(CultureInfo.InvariantCulture);
		var suffix = $"… ({number})";
		if (measure(suffix) > width)
		{
			return number;
		}

		var starts = StringInfo.ParseCombiningCharacters(name);
		var low = 0;
		var high = starts.Length - 1;
		while (low < high)
		{
			var middle = (low + high + 1) / 2;
			if (measure(name.Substring(0, starts[middle]) + suffix) <= width)
			{
				low = middle;
			}
			else
			{
				high = middle - 1;
			}
		}

		return name.Substring(0, starts[low]) + suffix;
	}

	// Canonical IDs contain only ASCII. Preserve the path before spending width on the namespace.
	private static string FitAddress(ContentId id, float width, Func<string, float> measure)
	{
		var suffix = "…:" + id.Path;
		var wholePath = measure(suffix) <= width;
		var low = 0;
		var high = wholePath ? id.Namespace.Length - 1 : id.Path.Length - 1;
		var best = wholePath ? suffix : "…";
		while (low <= high)
		{
			var count = (low + high) / 2;
			var label = wholePath
				? id.Namespace.Substring(0, count) + suffix
				: "…:" + id.Path.Substring(0, (count + 1) / 2) + "…" + id.Path.Substring(id.Path.Length - count / 2);
			if (measure(label) <= width)
			{
				best = label;
				low = count + 1;
			}
			else
			{
				high = count - 1;
			}
		}

		return best;
	}

	internal bool IsDataPath { get; init; }

	/// <summary>
	/// The command's own one-line description and, when the author shipped one, its catalogue key. The console prefers a catalogue sentence
	/// for the built-in verbs; for a mod's own verb these are what the row can show, and without them that row would be blank (user report
	/// 2026-11-02). A usage line is deliberately NOT carried: it never fits beside a row (user direction 2026-11-02 - the argument-by-argument
	/// hints are the progressive explanation, the syntax template is not).
	/// </summary>
	public string? Description { get; init; }

	/// <summary>The catalogue key for <see cref="Description"/>, when the command ships one in every language.</summary>
	public string? DescriptionKey { get; init; }
}
