using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.Runtime.Session.Commands;

/// <summary>
/// Give the same quantity and starting state to each distinct recipient.
/// <para>
/// The command is the control plane only — the cheat gate, the selector verdict and
/// the grammar. The mechanics are <see cref="PlayerItemGiveService"/>: the host
/// creates and delivers, a member's verb is a request whose answer arrives on the
/// wire. The gate runs before the target is resolved, the family's order: a closed
/// permission is answered before anything is looked up.
/// </para>
///
/// <para>
/// A member's command returns no line: its answer is the host's, and it will print
/// when it arrives. The host's own command returns the host's answer, which the
/// console prints at once.
/// </para>
/// </summary>
internal sealed class ItemGiveCommands(
	IPlayerInteractionControl playerInteraction,
	CheatVerbGate cheatVerbs,
	ItemDataTargets targets,
	ModContentResourceLocationSource items) : IConsoleCommandGroup
{
	private readonly IPlayerInteractionControl _playerInteraction = playerInteraction;
	private readonly CheatVerbGate _cheatVerbs = cheatVerbs;
	private readonly ItemDataTargets _targets = targets;

	[ConsoleCommand("give", "Give each selected player items with an optional starting state and count.", CommandPermission.Anyone, ItemGiveParser.Usage, CommandArgumentKind.Selector, CommandArgumentKind.ResourceLocation, CommandArgumentKind.Number, Gate = ConsoleCommandGate.Cheat)]
	internal ConsoleAnswer Give(IReadOnlyList<string> args)
	{
		if (args.Count < 3)
		{
			return ConsoleAnswer.Refused($"Usage: {ItemGiveParser.Usage}", "console.hint.usage");
		}

		var tokens = new List<string>(args.Count - 1);
		for (var i = 1; i < args.Count; i++)
		{
			tokens.Add(args[i]);
		}

		if (!ItemGiveParser.TryParseCommand(tokens, out var request, out var error))
		{
			return ConsoleAnswer.Refused(error!.Text, error.Key, [.. error.Args]);
		}

		if (_cheatVerbs.TryRefuse("give", out var refusal))
		{
			return refusal;
		}

		if (!ItemDefinitionId.TryResolve(request.DefinitionId, items, out var definitionId))
		{
			return ItemDefinitionId.Unknown(request.DefinitionId);
		}

		var owners = _targets.ResolveOwners(request.Selector, out var ownerRefusal);
		if (ownerRefusal is not null)
		{
			return ConsoleAnswer.Refused(ownerRefusal);
		}

		return CommandPlayerTargets.ApplyEach(owners,
			owner => _playerInteraction.GiveItem(owner, definitionId, request.Count, request.StateText));
	}

	internal static string[] LocalizeResult(IResourceLocationCatalog locations, string key, string[] args)
	{
		if (key is "give.answer.slot" or "give.answer.dropped" or "give.answer.carried_container" or "give.answer.worn_container" or "give.answer.quantity"
			&& args.Length >= 3)
		{
			// Keep wire arguments as definition IDs. Each reader has their own native and mod language tables.
			var entries = locations.Entries;
			args = [.. args];
			args[0] = ItemLabel(entries, args[0]);
			if (args.Length >= 5 && key is ("give.answer.carried_container" or "give.answer.worn_container"))
			{
				args[3] = ItemLabel(entries, args[3]);
			}
		}
		return args;
	}

	private static string ItemLabel(IReadOnlyList<ResourceLocationEntry> entries, string id)
	{
		foreach (var entry in entries)
		{
			if (entry.Kind == ModContentKind.Item && entry.Id.Path == id && !string.IsNullOrWhiteSpace(entry.DisplayName))
			{
				return entry.DisplayName!;
			}
		}
		return id;
	}
}
