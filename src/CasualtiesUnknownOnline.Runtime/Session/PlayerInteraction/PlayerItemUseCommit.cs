using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Commit a teammate gesture to the item ledger and refresh the same inventory tree for character saves and reconnects.</summary>
internal sealed class PlayerItemUseCommit(
	ISessionControl session,
	PlayerCharacterAccess characters,
	IItemControl items,
	ItemKernelAuthority kernel,
	ILogger log)
{
	internal ItemState? FindAuthoritativeItem(ulong itemId) => kernel.FindItem(itemId);

	/// <summary>Pickup and handover can precede the next character report. Only an unregistered initial grant needs the snapshot.</summary>
	internal bool TryResolveCarried(ulong owner, CharacterDataMsg snapshot, ulong itemId, out CharacterItemMsg item)
	{
		if (kernel.FindItem(itemId) is not { } current)
		{
			return CarriedItemUseTree.TryFind(snapshot.Items, itemId, out item);
		}

		item = null!;
		if (ItemLocationChain.HolderOf(current, kernel.FindItem) != owner)
		{
			return false;
		}

		var slot = current.Data.SlotIndex;
		if (current.Location.Kind == ItemLocationKind.Carried)
		{
			if (slot == -1 && snapshot.Items.Find(i => i.InstanceId == itemId) is { } listed)
			{
				slot = listed.SlotIndex;
			}
			// Worn roots are not offered. A child may be inside a worn pack and have no slot of its own.
			if (slot < 0)
			{
				return false;
			}
		}

		item = new KernelItemTree(kernel.QueryItems()).Project(current);
		item.SlotIndex = slot;
		return true;
	}

	internal void SaveBloodDraw(ulong owner, ulong donor, CharacterDataMsg donorAfter, ulong bagId)
	{
		RefreshInventory(owner, bagId, RootId(bagId));
		characters.SaveTreatment(owner, donor, donorAfter);
	}

	internal bool CommitItemAfterUse(ulong owner, CharacterItemMsg item, bool destroyed)
	{
		var id = item.InstanceId;
		var rootId = RootId(id);
		if (kernel.FindItem(id) is { } current)
		{
			if (ItemLocationChain.HolderOf(current, kernel.FindItem) != owner)
			{
				return false;
			}

			var committed = destroyed
				? kernel.TryDestroy(session.LocalSteamId, id, TerminalKind.Consumed, out _, out _)
				: UpdateItem(current, item);
			if (!committed)
			{
				return false;
			}
		}
		else if (!destroyed && !kernel.TrySpawnCarried(owner, id, item.ItemId, item, out _, out _))
		{
			return false;
		}
		RefreshInventory(owner, id, rootId);
		return true;
	}

	private bool UpdateItem(ItemState current, CharacterItemMsg item)
	{
		var host = session.LocalSteamId;
		var update = new UpdateItemStateCommand(kernel.NextOperationId(), new ActorId(host), kernel.CurrentRunEpoch,
			AuthorityKind.HostOnly, item.InstanceId, ItemKernelAuthority.ToKernelData(item), current.Revision)
		{
			ReplacementDefinition = current.Identity.DefinitionId == item.ItemId ? null : item.ItemId,
		};
		return kernel.TryExecuteHostCommand(update, host, "cross-player-use", out _, out _);
	}

	internal bool CommitWornItem(ulong owner, ulong target, CharacterItemMsg worn)
	{
		var id = worn.InstanceId;
		var rootId = RootId(id);
		var current = kernel.FindItem(id);
		if (current is { } known && ItemLocationChain.HolderOf(known, kernel.FindItem) != owner)
		{
			return false;
		}
		var committed = current?.Location.Kind switch
		{
			null => kernel.TrySpawnCarried(target, id, worn.ItemId, worn, out _, out _),
			ItemLocationKind.Contained => kernel.TryPickup(session.LocalSteamId, id, new ActorId(target), out _, out _, worn.SlotIndex),
			_ => kernel.TryTransfer(session.LocalSteamId, id, new ActorId(target), worn, out _, out _),
		};
		if (!committed)
		{
			return false;
		}
		RefreshInventory(owner, id, rootId);
		RefreshInventory(target, id, id);
		return true;
	}

	internal bool CommitItemAppliedToLimb(ulong owner, ulong itemId, ulong appliedOwner, int limbIndex, CharacterItemMsg item)
	{
		var rootId = RootId(itemId);
		if (kernel.FindItem(itemId) is null)
		{
			log.LogWarning("[ItemUse] Applied item {ItemId} had no registered row to relocate to limb {Limb} of {Target}.", itemId, limbIndex, appliedOwner);
		}
		else if (!kernel.TryApplyLimb(session.LocalSteamId, itemId, new ActorId(appliedOwner), limbIndex, item, out _, out _))
		{
			return false;
		}
		RefreshInventory(owner, itemId, rootId);
		return true;
	}

	private ulong RootId(ulong id) => kernel.FindItem(id) is { } current
		? ItemLocationChain.CarriedRootOf(current, kernel.FindItem)?.Identity.InstanceId ?? id
		: id;

	// Capture the root id before a move or consumption. Rebuild after it so no old child or sibling can be restored.
	private void RefreshInventory(ulong owner, ulong itemId, ulong rootId)
	{
		if (characters.GetCharacterData(owner) is not { } saved)
		{
			log.LogWarning("[ItemUse] Missing snapshot for {Owner} while projecting {ItemId}.", owner, itemId);
			return;
		}
		var snapshot = PlayerCharacterAccess.CloneCharacter(saved);
		var guest = owner != session.LocalSteamId;
		if (itemId != rootId)
		{
			CarriedItemUseTree.Remove(snapshot.Items, itemId);
			if (guest)
			{
				items.RemoveTransferredItem(owner, itemId);
			}
		}
		if (kernel.FindItem(rootId) is { } root && root.Location.Kind == ItemLocationKind.Carried && root.Location.Owner.Value == owner)
		{
			var projected = new KernelItemTree(kernel.QueryItems()).Project(root);
			var index = snapshot.Items.FindIndex(i => i.InstanceId == rootId);
			if (index >= 0)
			{
				snapshot.Items[index] = projected;
			}
			else
			{
				CarriedItemUseTree.Remove(snapshot.Items, rootId);
				if (projected.SlotIndex < -1 || (projected.SlotIndex >= 0 && !snapshot.Items.Exists(i => i.SlotIndex == projected.SlotIndex)))
				{
					snapshot.Items.Add(projected);
				}
			}
			if (guest)
			{
				items.RegisterTransferredItem(owner, rootId, PlayerCharacterAccess.CloneItem(projected));
			}
		}
		else
		{
			CarriedItemUseTree.Remove(snapshot.Items, rootId);
			if (guest)
			{
				items.RemoveTransferredItem(owner, rootId);
			}
		}
		characters.SaveCharacterData(owner, snapshot);
	}
}
