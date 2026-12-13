using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Data;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// The <c>/give</c> grammar, as tokens after the verb:
/// <c>[&lt;selector&gt;] &lt;itemId&gt;[{&lt;snbt&gt;}] [slot &lt;n&gt;]</c>.
///
/// <para>
/// The state is ATTACHED to the item id (decision 264), the shape the game's own save and
/// Minecraft's item argument have: <c>/give @p waterbottle{Liquids:[…],Condition:0.8}</c>.
/// The item id stays free text — whether the game knows it is the creation port's answer,
/// never this parser's guess — and only the part before the first <c>{</c> is the id.
/// </para>
///
/// <para>
/// The state must be a compound: it is overlaid onto the definition's captured state, so a
/// bare value or a list has nothing to overlay onto. A second token after the state is a
/// usage error rather than a value silently ignored, and the same rule applies to the
/// optional destination slot, which follows the state.
/// </para>
/// </summary>
internal static class ItemGiveParser
{
	internal const string Usage = "/give [<selector>] <itemId>[{<snbt>}] [slot <n>]";

	/// <summary>The wire request's own bound — the one the creation verbs' shared state parser states (<see cref="ItemStateText.MaxLength"/>).</summary>
	internal const int MaxStateLength = ItemStateText.MaxLength;

	private const string SlotKeyword = "slot";

	private const string IdKeyword = "id";

	private const string CursorKeyword = "cursor";

	/// <summary>Parses the tokens after the verb, or reports why they are not a give.</summary>
	internal static bool TryParse(IReadOnlyList<string> tokens, out ItemGiveRequest request, out string? error)
	{
		var accepted = TryParseCommand(tokens, out request, out var refusal);
		error = refusal?.Text;
		return accepted;
	}

	internal static bool TryParseCommand(IReadOnlyList<string> tokens, out ItemGiveRequest request, out GrantRefusal? error)
	{
		request = new ItemGiveRequest(null, "", -1, "");
		error = null;

		var next = 0;
		string? selector = null;
		if (tokens.Count > 0 && tokens[0].StartsWith("@", StringComparison.Ordinal))
		{
			selector = tokens[0];
			next = 1;
		}

		if (next >= tokens.Count)
		{
			error = new GrantRefusal($"Usage: {Usage}", "console.hint.usage");
			return false;
		}

		var token = tokens[next++];
		var brace = token.IndexOf('{');
		var typedId = brace < 0 ? token : token.Substring(0, brace);
		var stateText = brace < 0 ? null : token.Substring(brace);
		if (typedId.Length == 0)
		{
			error = new GrantRefusal($"No item id was given — name the game's own item id, e.g. /give @p bandage. Usage: {Usage}", "item.answer.refused_no_definition_id");
			return false;
		}

		if (typedId.IndexOfAny(['[', ']', '}']) >= 0)
		{
			error = new GrantRefusal($"the state attaches to the item id with '{{', e.g. /give @p <itemId>{{<key>:<value>}} — '{typedId}' is not an item id. Usage: {Usage}",
				"give.answer.invalid_id", typedId, "/give @p bandage{Condition:0.5f}");
			return false;
		}

		if (!ItemDefinitionId.TryParse(typedId, out var address, out error))
		{
			return false;
		}

		if (IsItemTargetKeyword(typedId, address))
		{
			// 'id', 'slot' and 'cursor' name an item on the read/write verbs. A give names the
			// body that RECEIVES the item and then the definition, so the word is answered
			// rather than read as a definition id the game would fail to find.
			error = new GrantRefusal($"'{typedId}' names an item, not a definition — /give names the body that receives the item, then the item id, e.g. /give @p bandage slot 2. Usage: {Usage}",
				"give.answer.target_keyword", typedId);
			return false;
		}

		if (!ItemStateText.TryParse(stateText, out _, out var canonical, out error))
		{
			return false;
		}

		var slot = -1;
		if (next < tokens.Count && IsKeyword(tokens[next], SlotKeyword))
		{
			if (next + 1 >= tokens.Count
				|| !int.TryParse(tokens[next + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot)
				|| slot < 0)
			{
				error = new GrantRefusal($"slot names a body slot index (0 or more). Usage: {Usage}", "give.answer.invalid_slot");
				return false;
			}

			next += 2;
		}

		if (next < tokens.Count)
		{
			error = tokens[next].StartsWith("{", StringComparison.Ordinal)
				? new GrantRefusal($"Usage: {Usage}", "give.answer.detached_state", "/give @p bandage{Condition:0.5f}")
				: new GrantRefusal($"Usage: {Usage}", "console.hint.usage");
			return false;
		}

		request = new ItemGiveRequest(selector, typedId, slot, canonical);
		return true;
	}

	/// <summary>
	/// Parses one state argument — the text attached to the item id here, or the text a
	/// member's request carried, which the host re-parses. Null or empty means "the
	/// definition's own captured state"; anything else must be a compound.
	/// <para>
	/// The rule itself is <see cref="ItemStateText"/>, shared with <c>/summon</c>: one
	/// parse, one canonical form, one length bound across the family's creation verbs.
	/// </para>
	/// </summary>
	internal static bool TryParseState(string? text, out SnbtCompound? state, out string canonical, out string? error)
	{
		var accepted = ItemStateText.TryParse(text, out state, out canonical, out var refusal);
		error = refusal?.Text;
		return accepted;
	}

	internal static bool IsItemTargetKeyword(string token, ContentId? address)
	{
		// An explicit mod address is unambiguous even if its path matches a target keyword.
		var path = address?.Path ?? token;
		return address is not { IsBuiltIn: false }
			&& (IsKeyword(path, IdKeyword) || IsKeyword(path, SlotKeyword) || IsKeyword(path, CursorKeyword));
	}

	private static bool IsKeyword(string token, string keyword) =>
		string.Equals(token, keyword, StringComparison.OrdinalIgnoreCase);
}
