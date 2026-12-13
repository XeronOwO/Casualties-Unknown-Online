using System.Globalization;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// ONE parser for the "state attached to a prefab id" argument the console's creation verbs take — <c>/give</c>
/// and <c>/summon</c> — so the two cannot drift about what a state text is: a compound, parsed by the family's one
/// SNBT parser, canonicalised by the one writer, and bounded by one length before it travels.
///
/// <para>
/// The bound applies to what TRAVELS as well as to what was typed: canonicalisation can grow the text (a plain
/// decimal gains its <c>d</c>, a single-quoted string gains escapes), so a line accepted under the typed length
/// must not be refused later by the host's canonical length. Empty or null means "the prefab's own captured
/// state", which is a legitimate answer rather than an error.
/// </para>
/// </summary>
internal static class ItemStateText
{
	/// <summary>The wire requests' own bound: the state text is re-parsed on the host, so its length is stated rather than unbounded.</summary>
	internal const int MaxLength = 4096;

	/// <summary>
	/// Parses one state argument. Null or empty means "the prefab's own captured state"; anything else must be a
	/// compound. <paramref name="canonical"/> is the text that travels, and it is what a lenient reader compares.
	/// </summary>
	internal static bool TryParse(string? text, out SnbtCompound? state, out string canonical, out GrantRefusal? error)
	{
		state = null;
		canonical = "";
		error = null;
		if (text is null || string.IsNullOrWhiteSpace(text))
		{
			return true;
		}

		if (text.Length > MaxLength)
		{
			error = TooLong(text.Length);
			return false;
		}

		if (!SnbtParser.TryParse(text, out var value, out var parseError, out var position, out var issue))
		{
			error = SyntaxRefusal(parseError!, position, issue);
			return false;
		}

		if (value is not SnbtCompound compound)
		{
			error = new GrantRefusal($"The state is a compound, e.g. {{<key>:<value>}} — got {value.Kind}.", "item.answer.expected_compound", "{Condition:0.5f}");
			return false;
		}

		state = compound;
		canonical = SnbtWriter.Write(compound);

		if (canonical.Length > MaxLength)
		{
			error = TooLong(canonical.Length);
			return false;
		}

		return true;
	}

	private static GrantRefusal TooLong(int length) => new GrantRefusal(
		$"the state is {length} character(s); at most {MaxLength} are accepted.", "item.answer.state_too_long",
		length.ToString(CultureInfo.InvariantCulture), MaxLength.ToString(CultureInfo.InvariantCulture));

	internal static GrantRefusal SyntaxRefusal(string error, int position, SnbtSyntaxIssue issue)
	{
		var text = $"The state is not SNBT: {error}";
		var at = position.ToString(CultureInfo.InvariantCulture);
		return issue switch
		{
			SnbtSyntaxIssue.Key => new GrantRefusal(text, "item.answer.snbt_key", at),
			SnbtSyntaxIssue.DuplicateKey => new GrantRefusal(text, "item.answer.snbt_duplicate", at),
			SnbtSyntaxIssue.Colon => new GrantRefusal(text, "item.answer.snbt_colon", at),
			SnbtSyntaxIssue.CompoundSeparator => new GrantRefusal(text, "item.answer.snbt_compound_separator", at, "}"),
			SnbtSyntaxIssue.ListSeparator => new GrantRefusal(text, "item.answer.snbt_list_separator", at),
			SnbtSyntaxIssue.Number => new GrantRefusal(text, "item.answer.snbt_number", at),
			SnbtSyntaxIssue.QuotedString => new GrantRefusal(text, "item.answer.snbt_quoted", at),
			SnbtSyntaxIssue.TypedArray => new GrantRefusal(text, "item.answer.snbt_array", at),
			SnbtSyntaxIssue.Operation => new GrantRefusal(text, "item.answer.snbt_operation", at),
			SnbtSyntaxIssue.Depth => new GrantRefusal(text, "item.answer.snbt_depth", at, SnbtParser.MaxDepth.ToString(CultureInfo.InvariantCulture)),
			SnbtSyntaxIssue.TrailingText => new GrantRefusal(text, "item.answer.snbt_trailing", at),
			_ => new GrantRefusal(text, "item.answer.snbt_value", at),
		};
	}
}
