using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Checks a manual destination against a character snapshot and resolves automatic deliveries.
/// </summary>
/// <remarks>
/// Its own type because these rules change for reasons the take ladder does not (a slot rule, an ordering, a substitution policy), and because the give path and
/// the take path must agree about them: both callers ask the same resolver instead of each carrying a copy.
/// </remarks>
internal sealed class ItemDestinationResolver(ILogger log)
{
	/// <summary>A created item prefers the requested slot and can use another free one.</summary>
	internal int ResolveDestinationSlot(CharacterDataMsg target, ulong recipient, int requestedSlot, string logTag = "[Take]")
	{
		var count = target.SlotCount > 0 ? target.SlotCount : 3;
		var occupied = false;
		foreach (var item in target.Items)
		{
			if (item.SlotIndex == requestedSlot)
			{
				occupied = true;
				break;
			}
		}

		if (requestedSlot >= 0 && requestedSlot < count && !occupied)
		{
			return requestedSlot;
		}

		var fallback = PlayerCharacterAccess.FirstEmptySlot(target);
		if (requestedSlot >= 0 && fallback >= 0)
		{
			log.LogInformation(
				"{Tag} destination slot {Slot} is not free for {To}; using slot {Fallback} instead.",
				logTag,
				requestedSlot,
				recipient,
				fallback);
		}

		return fallback;
	}

	/// <summary>Only a direct slot occupant can be displaced. A child shares its bag's slot number.</summary>
	internal static bool MatchesSlot(CharacterDataMsg target, int slot, ulong occupantId)
	{
		var count = target.SlotCount > 0 ? target.SlotCount : 3;
		if (!RemoteIntentSlotRelease.IsValidSlot(count, slot))
		{
			return false;
		}

		var found = false;
		foreach (var item in target.Items)
		{
			if (item.SlotIndex != slot)
			{
				continue;
			}

			if (found || occupantId == 0 || item.InstanceId != occupantId)
			{
				return false;
			}

			found = true;
		}

		return found == (occupantId != 0);
	}

	/// <summary>
	/// The ladder's candidates in rung order: the body's carried containers first (a slot of their own), then the worn ones. The adapter filters them to
	/// containers that can hold the item; the order is the ladder's, so the first fit is the rung the answer names.
	/// </summary>
	internal static List<CharacterItemMsg> ContainerCandidates(CharacterDataMsg target)
	{
		var candidates = new List<CharacterItemMsg>(target.Items.Count);
		foreach (var item in target.Items)
		{
			if (item.SlotIndex >= 0)
			{
				candidates.Add(item);
			}
		}

		foreach (var item in target.Items)
		{
			if (item.SlotIndex < 0)
			{
				candidates.Add(item);
			}
		}

		return candidates;
	}

	/// <summary>
	/// One item in a character snapshot, found by instance id anywhere in the tree — the destination of a container hand-over is named by id alone, and whether
	/// that item really is a container is the RECEIVING client's native decision, not this snapshot's.
	/// </summary>
	internal static CharacterItemMsg? FindCarriedItem(List<CharacterItemMsg> items, ulong instanceId) =>
		FindCarriedItem(items, instanceId, out _);

	internal static CharacterItemMsg? FindCarriedItem(List<CharacterItemMsg> items, ulong instanceId, out ulong parentId)
	{
		parentId = 0;
		foreach (var item in items)
		{
			if (item.InstanceId == instanceId)
			{
				return item;
			}

			if (FindCarriedItem(item.Contents, instanceId, out var parent) is { } nested)
			{
				parentId = parent != 0 ? parent : item.InstanceId;
				return nested;
			}
		}

		return null;
	}

	/// <summary>One line naming a destination, for the log: a slot, or the container's own parent slot.</summary>
	internal static string Describe(PlayerInventoryDestination destination, int slot, ulong containerId) =>
		destination == PlayerInventoryDestination.Container
			? $"inside container {containerId} (parent slot {slot})"
			: $"in slot {slot}";
}
