using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Kernel;

namespace CasualtiesUnknownOnline.GameState.Domains.Items;

/// <summary>
/// Items domain module. Phase A covered Spawn/PickUp/Drop/Destroy with unique
/// location and no Terminal resurrection; Phase B adds the saved-data payload,
/// state-update commands, carried transfers, and container-parent invariants.
/// The APPLIED family — an item that is the installed form of a limb component —
/// is decided by <see cref="LimbItemLocationRules"/> and reduced through the same
/// relocation event as every other move.
/// Reducers are deterministic and never touch ambient state.
/// </summary>
internal sealed class ItemDomainModule : IDomainModule
{
	public bool CanHandle(GameCommand command) => command switch
	{
		SpawnItemCommand or PickUpItemCommand or DropItemCommand or DestroyItemCommand
			or UpdateItemStateCommand or TransferItemCommand or ReassignItemOwnerCommand or CookItemCommand
			or ApplyLimbItemCommand or RemoveLimbItemCommand
			or SyncContainerItemsCommand or ResetWorldItemsCommand or SpendFleshRebuilderLoadCommand => true,
		_ => false,
	};

	public bool CanReduce(GameEvent @event) => @event is ItemEvent;

	public DomainDecision Decide(GameCommand command, KernelReadModel state, CommandContext context) =>
		command switch
		{
			SpawnItemCommand spawn => DecideSpawn(spawn, state),
			PickUpItemCommand pickup => DecidePickup(pickup, state),
			DropItemCommand drop => DecideDrop(drop, state),
			DestroyItemCommand destroy => DecideDestroy(destroy, state),
			SpendFleshRebuilderLoadCommand spend => FleshRebuilderLoadRules.Decide(spend, state),
			UpdateItemStateCommand update => ItemStateUpdateRules.Decide(update, state),
			TransferItemCommand transfer => DecideTransfer(transfer, state),
			ReassignItemOwnerCommand reassign => ItemOwnerReassignmentRules.Decide(reassign, state),
			ApplyLimbItemCommand apply => LimbItemLocationRules.DecideApply(apply, state),
			RemoveLimbItemCommand remove => LimbItemLocationRules.DecideRemove(remove, state),
			CookItemCommand cook => DecideCook(cook, state),
			SyncContainerItemsCommand sync => DecideSyncContainer(sync, state),
			ResetWorldItemsCommand => DomainDecision.Accept(new WorldItemsResetEvent()),
			_ => DomainDecision.Reject(RejectionReason.UnknownCommand, $"unknown item command {command.GetType().Name}"),
		};

	public void Reduce(GameEvent @event, MutableKernelState state)
	{
		switch (@event)
		{
			case ItemSpawnedEvent spawned:
				state.UpsertItem(new ItemState(spawned.Identity, spawned.Revision, spawned.Location)
				{
					Data = spawned.Data ?? ItemData.Empty
				});
				break;
			case ItemRelocatedEvent relocated:
				state.UpsertItem(BuildRelocated(relocated, state));
				break;
			case ItemDestroyedEvent destroyed:
				state.UpsertItem(BuildDestroyed(destroyed, state));
				break;
			case ItemDataUpdatedEvent updated:
				state.UpsertItem(new ItemState(updated.Identity, updated.NewRevision, CurrentLocation(state, updated.Identity.InstanceId))
				{
					Data = updated.NewData
				});
				break;
			case WorldItemsResetEvent:
				RemoveWorldRootedItems(state);
				break;
			default:
				throw new InvalidOperationException($"unknown item event {@event.GetType().Name}");
		}
	}

	public void AssertInvariants(KernelReadModel state)
	{
		HashSet<BatterySocket>? sockets = null;
		foreach (var item in state.Items.Values)
		{
			if (!BatterySocket.TryClaim(item.Location, ref sockets))
			{
				throw new InvalidOperationException($"item {item.Identity.InstanceId} has an invalid or duplicate charger slot");
			}

			if (item.Revision == 0)
			{
				throw new InvalidOperationException($"item {item.Identity.InstanceId} has revision 0");
			}

			switch (item.Location.Kind)
			{
				case ItemLocationKind.Carried when item.Location.Owner.Value == 0:
					throw new InvalidOperationException($"carried item {item.Identity.InstanceId} has no owner");
				case ItemLocationKind.Applied when item.Location.Owner.Value == 0:
					throw new InvalidOperationException($"applied item {item.Identity.InstanceId} has no limb owner");
				case ItemLocationKind.Applied when item.Location.LimbIndex < 0:
					throw new InvalidOperationException($"applied item {item.Identity.InstanceId} names no limb");
				case ItemLocationKind.Contained when item.Location.ParentItemId == 0:
					throw new InvalidOperationException($"contained item {item.Identity.InstanceId} has no parent");
				case ItemLocationKind.Contained:
					AssertContainedParentExists(state, item);
					break;
			}
		}

		ItemLocationChain.AssertNoContainerCycles(state.Items.Values, state.FindItem);
	}

	/// <summary>
	/// Drop every WORLD-ROOTED item — the layer boundary took the ground and
	/// everything on it. Carried items (and their contents) stay: the player
	/// carries them into the new layer. Terminal records stay too: a destroyed
	/// item is never resurrected, and removing its tombstone would let a stale
	/// spawn report re-create it.
	/// </summary>
	private static void RemoveWorldRootedItems(MutableKernelState state)
	{
		var worldRooted = state.Items.Values
			.Where(item => ItemLocationChain.IsWorldRooted(item, instanceId => FindMutableItem(state, instanceId)))
			.Select(item => item.Identity.InstanceId)
			.ToList();

		foreach (var instanceId in worldRooted)
		{
			state.RemoveItem(instanceId);
		}
	}

	private static ItemState? FindMutableItem(MutableKernelState state, ulong instanceId) =>
		state.TryGetItem(instanceId, out var item) ? item : null;

	private static bool ValidMotion(float x, float y, float angle, float spin) =>
		float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(angle) && float.IsFinite(spin);

	private static DomainDecision DecideSpawn(SpawnItemCommand command, KernelReadModel state)
	{
		if (!ValidMotion(command.VelocityX, command.VelocityY, command.Rotation, command.AngularVelocity))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "item spawn motion must be finite");
		}
		if (command.Location.Socket is not null)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "a charger accepts an existing battery only");
		}

		if (command.Location.Kind == ItemLocationKind.Terminal)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "an item cannot spawn directly into Terminal");
		}

		if (LimbItemLocationRules.RefuseAppliedCreation(command.Location) is { } refusal)
		{
			return refusal;
		}

		if (state.FindItem(command.Identity.InstanceId) is not null)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, $"item {command.Identity.InstanceId} already exists");
		}

		if (command.ExpectedRevision != 0)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision, $"new item {command.Identity.InstanceId} expects revision {command.ExpectedRevision}, not 0");
		}

		if (command.Location.Kind == ItemLocationKind.Contained)
		{
			var parent = state.FindItem(command.Location.ParentItemId);
			if (parent is null)
			{
				return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"container {command.Location.ParentItemId} does not exist");
			}

			if (parent.Value.Location.Kind == ItemLocationKind.Terminal)
			{
				return DomainDecision.Reject(RejectionReason.InvalidTransition, $"terminal container {command.Location.ParentItemId} cannot accept children");
			}
		}

		return DomainDecision.Accept(new ItemSpawnedEvent(
			command.Identity,
			1,
			command.Location,
			command.Data ?? ItemData.Empty,
			command.VelocityX,
			command.VelocityY,
			command.Rotation,
			command.FreshItemDrop,
			command.AngularVelocity));
	}

	private static DomainDecision DecidePickup(PickUpItemCommand command, KernelReadModel state)
	{
		var item = state.FindItem(command.InstanceId);
		if (item is null)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"item {command.InstanceId} does not exist");
		}

		if (item.Value.Location.Kind == ItemLocationKind.Terminal)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, $"terminal item {command.InstanceId} cannot be picked up");
		}

		if (item.Value.Location.Kind == ItemLocationKind.Carried)
		{
			// Carried is NOT a no-op, and this verdict is the convergence mechanism itself: a
			// pickup behind a LOST drop must be refused here — the host still holds the older
			// location, the refusal rolls this side's copy back, and the drop's own re-report
			// (which the guest keeps queued, sync-coverage row I5) is what makes the two sides
			// agree again. Accepting the report instead would let a stale pickup stand while the
			// older report then moves the item to the world underneath it.
			return DomainDecision.Reject(RejectionReason.Conflict, $"item {command.InstanceId} is already carried");
		}

		if (LimbItemLocationRules.RefuseInventoryGesture(command.InstanceId, item.Value.Location, "picked up") is { } refusal)
		{
			return refusal;
		}

		if (item.Value.Revision != command.ExpectedRevision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision,
				$"item {command.InstanceId} revision {item.Value.Revision} does not match expected {command.ExpectedRevision}");
		}

		return DomainDecision.Accept(new ItemRelocatedEvent(
			item.Value.Identity,
			item.Value.Revision,
			item.Value.Revision + 1,
			item.Value.Location,
			ItemLocation.Carried(command.NewOwner),
			command.LandingSlot is int slot && slot != -1 ? item.Value.Data with { SlotIndex = slot } : null));
	}

	private static DomainDecision DecideDrop(DropItemCommand command, KernelReadModel state)
	{
		if (!ValidMotion(command.VelocityX, command.VelocityY, command.Rotation, command.AngularVelocity))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "item drop motion must be finite");
		}
		var item = state.FindItem(command.InstanceId);
		if (item is null)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"item {command.InstanceId} does not exist");
		}

		if (item.Value.Location.Kind == ItemLocationKind.Terminal)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, $"terminal item {command.InstanceId} cannot be dropped");
		}
		if (item.Value.Location.Socket.HasValue)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, $"battery {command.InstanceId} must leave the charger through pickup before a drop");
		}

		if (LimbItemLocationRules.RefuseInventoryGesture(command.InstanceId, item.Value.Location, "dropped") is { } refusal)
		{
			return refusal;
		}

		var holder = ItemLocationChain.HolderOf(item.Value, state.FindItem);
		if (holder != 0 && holder != command.Actor.Value)
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized, $"item {command.InstanceId} is not owned by the dropping actor");
		}

		if (command.NewLocation.Kind is not (ItemLocationKind.World or ItemLocationKind.Contained))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, $"drop target must be World or Contained");
		}

		if (command.NewLocation.Socket is { } socket && (command.Authority != AuthorityKind.HostOnly
			|| item.Value.Location != ItemLocation.Carried(command.Actor) || !socket.Valid
			|| command.NewLocation.Kind != ItemLocationKind.World || command.NewLocation.ParentItemId != 0
			|| state.Items.Values.Any(other => other.Location.Socket == socket)))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "charger slot unavailable or invalid deposit");
		}

		if (command.NewLocation.Kind == ItemLocationKind.Contained || command.NewLocation.ParentItemId != 0)
		{
			var parent = state.FindItem(command.NewLocation.ParentItemId);
			if (parent is null && command.NewLocation.Kind == ItemLocationKind.Contained)
			{
				return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"container {command.NewLocation.ParentItemId} does not exist");
			}

			if (parent?.Location.Kind == ItemLocationKind.Terminal)
			{
				return DomainDecision.Reject(RejectionReason.InvalidTransition, $"terminal container {command.NewLocation.ParentItemId} cannot accept children");
			}
			if (parent is { } target && ItemLocationChain.CarriedRootOf(target, state.FindItem) is { } root && root.Location.Owner != command.Actor)
			{
				return DomainDecision.Reject(RejectionReason.NotAuthorized, "drop destination belongs to another player");
			}
		}

		if (item.Value.Revision != command.ExpectedRevision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision,
				$"item {command.InstanceId} revision {item.Value.Revision} does not match expected {command.ExpectedRevision}");
		}

		return DomainDecision.Accept(new ItemRelocatedEvent(
			item.Value.Identity,
			item.Value.Revision,
			item.Value.Revision + 1,
			item.Value.Location,
			command.NewLocation,
			command.Data ?? item.Value.Data,
			command.VelocityX,
			command.VelocityY,
			command.Rotation,
			command.AngularVelocity));
	}

	private static DomainDecision DecideDestroy(DestroyItemCommand command, KernelReadModel state)
	{
		var item = state.FindItem(command.InstanceId);
		if (item is null)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"item {command.InstanceId} does not exist");
		}

		if (item.Value.Location.Kind == ItemLocationKind.Terminal)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, $"terminal item {command.InstanceId} cannot be destroyed again");
		}

		if (command.RequiredCarriedItem is { } required
			&& (required.Holder.Value == 0 || item.Value.Identity.DefinitionId != required.DefinitionId
				|| ItemLocationChain.HolderOf(item.Value, state.FindItem) != required.Holder.Value))
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized,
				$"item {command.InstanceId} is not the required {required.DefinitionId} held by {required.Holder.Value}");
		}

		if (item.Value.Revision != command.ExpectedRevision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision,
				$"item {command.InstanceId} revision {item.Value.Revision} does not match expected {command.ExpectedRevision}");
		}

		return DomainDecision.Accept(new ItemDestroyedEvent(
			item.Value.Identity,
			item.Value.Revision + 1,
			ItemLocation.Terminal(),
			command.TerminalKind));
	}

	private static DomainDecision DecideTransfer(TransferItemCommand command, KernelReadModel state)
	{
		var item = state.FindItem(command.InstanceId);
		if (item is null)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate, $"item {command.InstanceId} does not exist");
		}

		if (item.Value.Location.Kind != ItemLocationKind.Carried)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, $"transfer requires a carried item, current {item.Value.Location.Kind}");
		}

		if (item.Value.Revision != command.ExpectedRevision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision,
				$"item {command.InstanceId} revision {item.Value.Revision} does not match expected {command.ExpectedRevision}");
		}

		return DomainDecision.Accept(new ItemRelocatedEvent(
			item.Value.Identity,
			item.Value.Revision,
			item.Value.Revision + 1,
			item.Value.Location,
			ItemLocation.Carried(command.NewOwner),
			command.NewData ?? item.Value.Data));
	}

	private static DomainDecision DecideSyncContainer(SyncContainerItemsCommand command, KernelReadModel state)
	{
		var parentId = command.ParentIdentity.InstanceId;
		var parent = state.FindItem(parentId);
		var events = new List<GameEvent>();
		if (parent is null)
		{
			events.Add(new ItemSpawnedEvent(
				command.ParentIdentity,
				1,
				ItemLocation.Carried(command.Actor),
				command.ParentData));
		}
		else
		{
			if (parent.Value.Location.Kind == ItemLocationKind.Terminal)
			{
				return DomainDecision.Reject(RejectionReason.InvalidTransition,
					$"terminal container {parentId} cannot accept children");
			}

			if (!parent.Value.Data.SemanticallyEquals(command.ParentData))
			{
				events.Add(new ItemDataUpdatedEvent(
					parent.Value.Identity,
					parent.Value.Revision,
					parent.Value.Revision + 1,
					parent.Value.Data,
					command.ParentData));
			}
		}

		var desired = new HashSet<ulong>();
		foreach (var child in command.Children)
		{
			if (child.InstanceId == 0 || !desired.Add(child.InstanceId))
			{
				continue;
			}

			var current = state.FindItem(child.InstanceId);
			if (current is null)
			{
				events.Add(new ItemSpawnedEvent(
					new ItemIdentity(child.InstanceId, child.DefinitionId),
					1,
					ItemLocation.Contained(command.Actor, child.ParentItemId),
					child.Data));
				continue;
			}

			if (current.Value.Location.Kind == ItemLocationKind.Terminal)
			{
				return DomainDecision.Reject(RejectionReason.InvalidTransition,
					$"terminal child {child.InstanceId} cannot re-enter container {parentId}");
			}
			// A carried-tree report can arrive after its operator's deposit. A real move from
			// the world to a bag first commits the native pickup, which releases the socket.
			if (current.Value.Location.Socket.HasValue)
			{
				return DomainDecision.Reject(RejectionReason.Conflict,
					$"battery {child.InstanceId} is still charging and cannot enter container {parentId}");
			}

			var sameParent = current.Value.Location.Kind == ItemLocationKind.Contained
				&& current.Value.Location.ParentItemId == child.ParentItemId;
			if (sameParent && current.Value.Data.SemanticallyEquals(child.Data))
			{
				continue;
			}

			if (sameParent)
			{
				events.Add(new ItemDataUpdatedEvent(
					current.Value.Identity,
					current.Value.Revision,
					current.Value.Revision + 1,
					current.Value.Data,
					child.Data));
			}
			else
			{
				events.Add(new ItemRelocatedEvent(
					current.Value.Identity,
					current.Value.Revision,
					current.Value.Revision + 1,
					current.Value.Location,
					ItemLocation.Contained(command.Actor, child.ParentItemId),
					child.Data));
			}
		}

		var stale = state.Items.Values
			.Where(i =>
				i.Location.Kind == ItemLocationKind.Contained
				&& !desired.Contains(i.Identity.InstanceId)
				&& ItemLocationChain.IsDescendantOf(i.Identity.InstanceId, parentId, state.FindItem))
			.Select(i => (Id: i.Identity.InstanceId, Depth: ItemLocationChain.ContainedDepth(i.Identity.InstanceId, parentId, state.FindItem)))
			.OrderByDescending(x => x.Depth)
			.ToList();

		foreach (var (id, _) in stale)
		{
			var current = state.FindItem(id);
			if (current is null)
			{
				continue;
			}

			events.Add(new ItemDestroyedEvent(
				current.Value.Identity,
				current.Value.Revision + 1,
				ItemLocation.Terminal(),
				TerminalKind.ReplacedBy));
		}

		return DomainDecision.Accept([.. events]);
	}

	private static DomainDecision DecideCook(CookItemCommand command, KernelReadModel state)
	{
		if (state.FindItem(command.CookedIdentity.InstanceId) is not null)
		{
			return DomainDecision.Reject(RejectionReason.Conflict,
				$"cooked item {command.CookedIdentity.InstanceId} already exists");
		}

		var source = state.FindItem(command.SourceIdentity.InstanceId);
		if (source is null || source.Value.Location.Kind == ItemLocationKind.Terminal)
		{
			// Accept-first: a native cooker observation may precede the source
			// entering the kernel. The product is still committed; a source that
			// already reached Terminal has no further destroy to record.
			return DomainDecision.Accept(
				new ItemSpawnedEvent(
					command.CookedIdentity,
					1,
					command.CookedLocation,
					command.CookedData ?? ItemData.Empty));
		}

		if (LimbItemLocationRules.RefuseInventoryGesture(command.SourceIdentity.InstanceId, source.Value.Location, "cooked") is { } refusal)
		{
			return refusal;
		}

		if (source.Value.Revision != command.ExpectedSourceRevision)
		{
			return DomainDecision.Reject(RejectionReason.WrongRevision,
				$"source item {command.SourceIdentity.InstanceId} revision {source.Value.Revision} does not match expected {command.ExpectedSourceRevision}");
		}

		return DomainDecision.Accept(
			new ItemDestroyedEvent(
				source.Value.Identity,
				source.Value.Revision + 1,
				ItemLocation.Terminal(),
				TerminalKind.ReplacedBy),
			new ItemSpawnedEvent(
				command.CookedIdentity,
				1,
				command.CookedLocation,
				command.CookedData ?? ItemData.Empty));
	}

	private static ItemState BuildRelocated(ItemRelocatedEvent relocated, MutableKernelState state)
	{
		var current = state.TryGetItem(relocated.Identity.InstanceId, out var existing)
			? existing
			: new ItemState(relocated.Identity, relocated.OldRevision, relocated.OldLocation);
		return new ItemState(relocated.Identity, relocated.NewRevision, relocated.NewLocation)
		{
			Data = relocated.NewData ?? current.Data
		};
	}

	private static ItemState BuildDestroyed(ItemDestroyedEvent destroyed, MutableKernelState state)
	{
		var data = state.TryGetItem(destroyed.Identity.InstanceId, out var existing)
			? existing.Data
			: ItemData.Empty;
		return new ItemState(destroyed.Identity, destroyed.Revision, destroyed.TerminalLocation)
		{
			Data = data
		};
	}

	private static ItemLocation CurrentLocation(MutableKernelState state, ulong instanceId) =>
		state.TryGetItem(instanceId, out var item) ? item.Location : ItemLocation.Terminal();

	private static void AssertContainedParentExists(KernelReadModel state, ItemState item)
	{
		var parent = state.FindItem(item.Location.ParentItemId);
		if (parent is null)
		{
			throw new InvalidOperationException($"contained item {item.Identity.InstanceId} has missing parent {item.Location.ParentItemId}");
		}

		if (parent.Value.Location.Kind == ItemLocationKind.Terminal)
		{
			throw new InvalidOperationException($"contained item {item.Identity.InstanceId} has a terminal parent");
		}

		if (parent.Value.Identity.InstanceId == item.Identity.InstanceId)
		{
			throw new InvalidOperationException($"item {item.Identity.InstanceId} is its own parent");
		}
	}
}
