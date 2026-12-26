using System;
using System.Collections.Generic;
using System.Globalization;
using CasualtiesUnknownOnline.Runtime.GameAdapter;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Entity and item groups share the native position syntax. Only a loose
/// item accepts a separate state document. A direct ID names an entity.
/// </summary>
internal static class WorldSummonParser
{
	internal const string Usage = "/summon entity <id> [position] or /summon item <id> [position] [state]";

	/// <summary>The type word that names a loose item entity.</summary>
	internal const string ItemKeyword = "item";
	internal const string EntityKeyword = "entity";

	internal static WorldSummonKind? Group(string token) =>
		IsKeyword(token, ItemKeyword) ? WorldSummonKind.Item
		: IsKeyword(token, EntityKeyword) ? WorldSummonKind.Entity : null;

	/// <summary>The position vocabulary, quoted by refusals so an operator reads the accepted words rather than guessing.</summary>
	internal const string PositionHelp = "cursor | player | random | <x>,<y>";

	/// <summary>Parses the tokens after the verb, or reports why they are not a summon.</summary>
	internal static bool TryParse(IReadOnlyList<string> tokens, out WorldSummonRequest request, out string? error)
	{
		var accepted = TryParseCommand(tokens, out request, out var refusal);
		error = refusal?.Text;
		return accepted;
	}

	internal static bool TryParseCommand(IReadOnlyList<string> tokens, out WorldSummonRequest request, out GrantRefusal? error)
	{
		request = new WorldSummonRequest("", WorldSummonKind.Entity, WorldSummonPosition.Default, "");
		error = null;

		if (tokens.Count == 0)
		{
			error = new GrantRefusal($"Usage: {Usage}", "console.hint.usage");
			return false;
		}

		var kind = WorldSummonKind.Entity;
		var next = 0;
		if (Group(tokens[0]) is { } group)
		{
			kind = group;
			next = 1;
			if (tokens.Count == 1)
			{
				if (group == WorldSummonKind.Entity)
				{
					error = new GrantRefusal($"Supply the entity ID after entity. Usage: {Usage}", "summon.answer.missing_entity");
					return false;
				}

				error = new GrantRefusal($"{ItemKeyword} names a loose item entity and needs the item definition: /summon item <itemId> [<position>] [<snbt-state>]. Usage: {Usage}", "summon.answer.missing_item");
				return false;
			}
		}

		var typedPrefabId = tokens[next++];
		if (typedPrefabId.Length == 0)
		{
			error = new GrantRefusal($"No prefab id was given — name the game's own item id or prefab id, e.g. /summon item bandage. Usage: {Usage}", "summon.answer.refused_no_prefab_id");
			return false;
		}

		if (typedPrefabId.IndexOfAny(['{', '}', '[', ']']) >= 0)
		{
			// The state is its own argument here; the attached form is the shape a reader of /give would try.
			// The correction names the form, not the rejected line, and does not assume the id's family: a bare
			// id may be an item definition, which needs the type word as well.
			error = new GrantRefusal($"The state is its own argument, not attached to the id: /summon item <itemId> [<position>] {{<key>:<value>}}. Only an item takes state, e.g. /summon item bandage player {{Condition:0.5f}}. Usage: {Usage}",
				"summon.answer.attached_state", "/summon item bandage player {Condition:0.5f}");
			return false;
		}

		// Entity prefab ids are passed through to the game, not interpreted as item addresses.
		if (kind == WorldSummonKind.Item && !ItemDefinitionId.TryParse(typedPrefabId, out _, out error))
		{
			return false;
		}

		var position = WorldSummonPosition.Default;
		var stateText = "";
		if (next < tokens.Count && !IsStateToken(tokens[next]))
		{
			if (!TryParsePosition(tokens[next], out position, out error))
			{
				return false;
			}

			next++;
		}

		if (next < tokens.Count)
		{
			if (!IsStateToken(tokens[next]))
			{
				error = new GrantRefusal($"'{tokens[next]}' is not the state — the state is a compound, e.g. {{Condition:0.5f}}. Usage: {Usage}",
					"item.answer.expected_compound", "{Condition:0.5f}");
				return false;
			}

			// Let the adapter distinguish an item missing its type word from an entity that takes no state.
			if (!ItemStateText.TryParse(tokens[next], out _, out stateText, out error))
			{
				return false;
			}

			next++;
		}

		if (next < tokens.Count)
		{
			error = new GrantRefusal($"Usage: {Usage}", "console.hint.usage");
			return false;
		}

		request = new WorldSummonRequest(typedPrefabId, kind, position, stateText);
		return true;
	}

	/// <summary>One position token: a native keyword (case-insensitive), or a literal <c>&lt;x&gt;,&lt;y&gt;</c> pair of invariant floats.</summary>
	internal static bool TryParsePosition(string token, out WorldSummonPosition position, out GrantRefusal? error)
	{
		position = WorldSummonPosition.Default;
		error = null;

		if (IsKeyword(token, "cursor"))
		{
			position = new WorldSummonPosition(WorldSummonAnchor.Cursor, 0f, 0f);
			return true;
		}

		if (IsKeyword(token, "player"))
		{
			position = new WorldSummonPosition(WorldSummonAnchor.Player, 0f, 0f);
			return true;
		}

		if (IsKeyword(token, "random"))
		{
			position = new WorldSummonPosition(WorldSummonAnchor.Random, 0f, 0f);
			return true;
		}

		var comma = token.IndexOf(',');
		if (comma > 0
			&& float.TryParse(token.Substring(0, comma), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
			&& float.TryParse(token.Substring(comma + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
			&& !float.IsNaN(x)
			&& !float.IsInfinity(x)
			&& !float.IsNaN(y)
			&& !float.IsInfinity(y))
		{
			position = new WorldSummonPosition(null, x, y);
			return true;
		}

		error = new GrantRefusal($"'{token}' is not a position — use {PositionHelp}. Usage: {Usage}", "summon.answer.invalid_position", token, PositionHelp);
		return false;
	}

	private static bool IsStateToken(string token) => token.StartsWith("{", StringComparison.Ordinal);

	private static bool IsKeyword(string token, string keyword) =>
		string.Equals(token, keyword, StringComparison.OrdinalIgnoreCase);
}
