using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Publish the transfer only after custody and both character snapshots agree.</summary>
internal sealed class InventoryTransferSettlement(
	ISessionControl session, ItemKernelAuthority kernel, CharacterDataStore store, IItemControl items)
{
	internal bool TryCommit(PlayerInventoryTransferMsg transfer, CharacterDataMsg source, CharacterDataMsg target,
		CharacterItemMsg? occupant = null)
	{
		var from = transfer.FromSteamId;
		var to = transfer.ToSteamId;
		var item = transfer.Item!;
		var id = item.InstanceId;
		var host = new ActorId(session.LocalSteamId);
		var recipient = new ActorId(to);
		var op = kernel.NextOperationId();
		var epoch = kernel.CurrentRunEpoch;
		const AuthorityKind authority = AuthorityKind.HostOnly;
		var commands = new List<GameCommand>();
		var payload = PlayerInteractionKernelCodec.FromCharacterItem(item);
		var previous = kernel.FindItem(id);
		// Removal has already happened in the cloned source. Find the affected root in the original tree.
		var sourceRootId = from == host.Value ? 0 : store.GetSavedCharacter(from)?.Items
			.Find(i => ItemDestinationResolver.FindCarriedItem(i.Contents, id) is not null)?.InstanceId
			?? previous?.Location.ParentItemId ?? 0;
		var parentId = transfer.TargetParentItemId;
		var receivingRoot = item;
		if (parentId != 0)
		{
			var parent = target.Items.Find(i => i.InstanceId == parentId);
			if (parent is null || !EnsureCarried(parent))
			{
				return false;
			}
			receivingRoot = parent;
		}

		// Starting gear may be known only from the player's snapshot. Register it before the native
		// drop arrives so that a guest can report the displacement under its original identity.
		if (occupant is not null && !EnsureCarried(occupant))
		{
			return false;
		}

		// In snapshots a child shares its parent's slot. It has no independent slot in the kernel.
		var data = parentId == 0 ? payload.Data : payload.Data with { SlotIndex = -1 };
		var destination = parentId == 0 ? ItemLocation.Carried(recipient) : ItemLocation.Contained(recipient, parentId);
		if (previous is not { } row)
		{
			commands.Add(new SpawnItemCommand(op, host, epoch, authority, payload.Identity, destination, 0, data));
		}
		else if (row.Identity != payload.Identity || ItemLocationChain.HolderOf(row, kernel.FindItem) != from)
		{
			return false;
		}
		else
		{
			if (row.Location.Kind == ItemLocationKind.Contained)
			{
				commands.Add(new PickUpItemCommand(op, host, epoch, authority, id, recipient, row.Revision));
				if (parentId == 0)
				{
					commands.Add(new UpdateItemStateCommand(op, host, epoch, authority, id, data, row.Revision + 1));
				}
			}
			else
			{
				commands.Add(new TransferItemCommand(op, host, epoch, authority, id, recipient, data, row.Revision));
			}

			if (parentId != 0)
			{
				commands.Add(new DropItemCommand(op, recipient, epoch, authority, id, destination, row.Revision + 1, data));
			}
		}

		commands.Add(new RecordPlayerInventoryTransferCommand(op, host, epoch, authority, from, to, payload,
			transfer.TargetParentItemId, transfer.Destination, transfer.ExactDestination, transfer.Returned, transfer.OccupantId,
			transfer.SuppressContainerSound));
		var batch = new CompositeGameCommand(op, host, epoch, authority, commands);
		return kernel.TryExecuteHostCommand(batch, host.Value, "inventory-transfer", out _, out _, () =>
		{
			store.StoreCommittedCharacter(from, source);
			store.StoreCommittedCharacter(to, target);
			if (from != host.Value)
			{
				items.RemoveTransferredItem(from, id);
				if (sourceRootId != 0 && source.Items.Find(i => i.InstanceId == sourceRootId) is { } root
					&& kernel.FindItem(sourceRootId) is { } bag && bag.Location == ItemLocation.Carried(new ActorId(from))
					&& bag.Identity.DefinitionId == root.ItemId)
				{
					items.RegisterTransferredItem(from, sourceRootId, PlayerCharacterAccess.CloneItem(root));
				}
			}

			if (to != host.Value)
			{
				items.RegisterTransferredItem(to, receivingRoot.InstanceId, PlayerCharacterAccess.CloneItem(receivingRoot));
			}
		});

		bool EnsureCarried(CharacterItemMsg carried)
		{
			if (kernel.FindItem(carried.InstanceId) is { } known)
			{
				return known.Location == ItemLocation.Carried(recipient) && known.Identity.DefinitionId == carried.ItemId;
			}

			commands.Add(new SpawnItemCommand(op, host, epoch, authority, new ItemIdentity(carried.InstanceId, carried.ItemId),
				ItemLocation.Carried(recipient), 0, ItemKernelCodec.ToKernelData(carried)));
			return true;
		}
	}
}
