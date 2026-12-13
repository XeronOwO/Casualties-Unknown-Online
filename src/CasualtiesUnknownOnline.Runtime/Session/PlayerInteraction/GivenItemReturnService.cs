using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Undo a committed release that the receiving body could no longer apply.</summary>
internal sealed class GivenItemReturnService(
	ISessionControl session, PlayerCharacterAccess characters, ItemKernelAuthority kernel, InventoryTransferSettlement settlement)
{
	internal sealed record ReturnAddress(int Slot, ulong ContainerId, CharacterItemMsg? Occupant);

	internal ReturnAddress Remember(RemoteInventoryIntentMsg msg)
	{
		var source = characters.GetCharacterData(msg.OwnerSteamId);
		ulong parentId = 0;
		var item = source is null ? null : ItemDestinationResolver.FindCarriedItem(source.Items, msg.ItemInstanceId, out parentId);
		var occupant = msg.TargetItemInstanceId == 0 ? null : characters.GetCharacterData(msg.TargetBodySteamId)?.Items
			.Find(i => i.InstanceId == msg.TargetItemInstanceId && i.SlotIndex == msg.TargetSlotIndex);
		return new ReturnAddress(item?.SlotIndex ?? -1, parentId, occupant is null ? null : PlayerCharacterAccess.CloneItem(occupant));
	}

	internal string? Return(ulong receiver, ulong giver, ulong itemId, ReturnAddress origin, ContainerChildTransfer? move)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive)
		{
			return "the return is not a host action in this session.";
		}

		var fromData = characters.GetCharacterData(receiver);
		var toData = characters.GetCharacterData(giver);
		if (fromData is null || toData is null)
		{
			return "the return names a player the host no longer holds.";
		}

		var from = PlayerCharacterAccess.CloneCharacter(fromData);
		var to = PlayerCharacterAccess.CloneCharacter(toData);
		if (move is null ? !PlayerInventoryTakeService.TryFindAndRemove(from.Items, itemId, out var item)
			: !move.TryRecoverChild(from, to, itemId, out item))
		{
			return $"{receiver} no longer holds item {itemId}, so there is nothing to return.";
		}

		// The snapshot reserved the destination before the live pickup. A real drop or a newer slot
		// report takes precedence over the occupant the operator saw at release.
		if (origin.Occupant is { } old && ItemDestinationResolver.MatchesSlot(from, old.SlotIndex, 0)
			&& ItemDestinationResolver.FindCarriedItem(from.Items, old.InstanceId) is null
			&& kernel.FindItem(old.InstanceId) is { } row && row.Location == ItemLocation.Carried(new ActorId(receiver))
			&& row.Data.SlotIndex == old.SlotIndex)
		{
			from.Items.Add(old);
		}

		var parent = origin.ContainerId == 0 ? null : ItemDestinationResolver.FindCarriedItem(to.Items, origin.ContainerId);
		if (parent is not null)
		{
			item.SlotIndex = parent.SlotIndex;
			parent.Contents.Add(item);
		}
		else
		{
			item.SlotIndex = origin.ContainerId == 0 && ItemDestinationResolver.MatchesSlot(to, origin.Slot, 0)
				? origin.Slot : PlayerCharacterAccess.FirstEmptySlot(to);
			if (item.SlotIndex < 0)
			{
				return $"{giver} has no free slot to return item {itemId} to.";
			}

			to.Items.Add(item);
		}

		var transfer = new PlayerInventoryTransferMsg
		{
			FromSteamId = receiver,
			ToSteamId = giver,
			Item = item,
			Returned = true,
			SuppressContainerSound = move is not null,
			TargetParentItemId = parent?.InstanceId ?? 0,
			Destination = parent is null ? PlayerInventoryDestination.BodySlot : PlayerInventoryDestination.Container,
		};
		return settlement.TryCommit(transfer, from, to) ? null : "custody changed before the item could be returned.";
	}
}
