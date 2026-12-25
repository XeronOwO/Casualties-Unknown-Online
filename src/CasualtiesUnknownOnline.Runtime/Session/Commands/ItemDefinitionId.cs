using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Content;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Keep a typed namespace through syntax and permission checks. The game's table, wire and saves
/// use bare ids, but a namespace may only be dropped when it names the owner of that key.
/// </summary>
internal static class ItemDefinitionId
{
	internal static bool TryParse(string token, out ContentId? address, out GrantRefusal? error)
	{
		address = null;
		error = null;
		if (string.IsNullOrWhiteSpace(token))
		{
			error = new GrantRefusal("No item id was given.", "item.answer.refused_no_definition_id");
			return false;
		}

		if (token.IndexOf(ContentId.Separator) < 0)
		{
			return true;
		}

		if (!ContentId.TryParse(token, out var id))
		{
			const string example = ContentId.BuiltInNamespace + ":bandage";
			error = new GrantRefusal($"'{token}' is not a namespaced ID. Use namespace:path, e.g. {example}.",
				"item.answer.invalid_address", token, example);
			return false;
		}

		address = id;
		return true;
	}

	internal static bool TryResolve(string token, ModContentResourceLocationSource items, out string definitionId, bool give = false)
	{
		definitionId = token;
		if (!TryParse(token, out var address, out _) || (give && ItemGiveParser.IsItemTargetKeyword(token, address)))
		{
			return false;
		}

		var bareId = address?.Path ?? token;
		if (!items.OwnsItemAddress(bareId, address))
		{
			return false;
		}

		definitionId = bareId;
		return true;
	}

	internal static ConsoleAnswer Unknown(string token) => ConsoleAnswer.Refused(
		$"No item definition '{token}' is known to this game.", "item.answer.refused_unknown_definition", token);
}
