using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Remote world-item application: everything a received message does to the
/// local scene — materialize (or bind a generation-time object), re-place,
/// bind containers, kill, roll back and apply corrections. The snapshot
/// reconcile lives in <see cref="ItemReconcile"/>. Owns the "applying remote"
/// guard: the local-report hooks (ItemWorldSync) read it so a remote
/// application never echoes back as a local report.
/// </summary>
internal sealed class ItemApplication
{
	private readonly IItemControl _items;
	private readonly IWorldControl _world;
	private readonly GuestCommandReconciliation _guestCommands;
	private readonly ILogger<ItemApplication> _log;
	private readonly ItemCookReplayApplier _cookReplay;
	private readonly RemoteItemSceneOps _scene;
	private readonly StandingItemMaterializer _standing;
	private readonly Func<bool> _worldItemsPending;

	internal ItemApplication(
		IItemControl items,
		IWorldControl world,
		ISessionControl session,
		GuestCommandReconciliation guestCommands,
		StandingItemMaterializer standing,
		Func<bool> worldItemsPending,
		ILogger<ItemApplication> log)
	{
		_items = items;
		_world = world;
		_guestCommands = guestCommands;
		_log = log;
		_standing = standing;
		_worldItemsPending = worldItemsPending;
		_scene = new RemoteItemSceneOps(session, standing, items, log);
		_cookReplay = new ItemCookReplayApplier(this, standing, session, log);
	}

	internal void BindToSession()
	{
		_items.ItemSpawned += OnRemoteItemSpawned;
		_items.ItemPickedUp += OnRemoteItemPickedUp;
		_items.ItemDropped += OnRemoteItemDropped;
		_items.ItemDestroyed += OnRemoteItemDestroyed;
		_items.ItemCookedReceived += _cookReplay.OnRemoteItemCooked;
		_items.ItemRejected += OnItemRejected;
		_items.ItemCorrectionReceived += OnItemCorrection;
	}

	internal void Unbind()
	{
		_items.ItemSpawned -= OnRemoteItemSpawned;
		_items.ItemPickedUp -= OnRemoteItemPickedUp;
		_items.ItemDropped -= OnRemoteItemDropped;
		_items.ItemDestroyed -= OnRemoteItemDestroyed;
		_items.ItemCookedReceived -= _cookReplay.OnRemoteItemCooked;
		_items.ItemRejected -= OnItemRejected;
		_items.ItemCorrectionReceived -= OnItemCorrection;
	}

	/// <summary>A world item now exists on a remote side — materialize it locally (full state: condition + components + contents).</summary>
	private void OnRemoteItemSpawned(WorldItem worldItem)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			_scene.SpawnWorldItem(worldItem);
		}
	}

	/// <summary>
	/// A world item left the world into someone's inventory. We never receive
	/// the broadcast of our own successful pickup (the source is excluded), so
	/// this is someone else taking it — remove our world copy (if we still
	/// have one). An item that is NOT a world item on this side (inside an
	/// inventory) is left untouched: this side owns that copy already, the
	/// peer took its own — rolling it back would yank the item out of this
	/// side's inventory ("a duplicate fell out of the hand" — the item id
	/// matched the local carried item via a leftover world phantom).
	/// A lost optimistic-pickup race rolls back through ItemReject, never here.
	/// </summary>
	private void OnRemoteItemPickedUp(ulong itemId)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var item = FindWorldItem(itemId);
			if (item != null && ItemWorldSync.IsWorldItem(item)) // Unity objects — ==
			{
				_scene.KillRemoteItem(item);
			}
		}
	}

	private void OnRemoteItemDropped(ulong itemId, CharacterItemMsg itemState, NetVector2 pos, NetVector2 vel, ulong parentItemId, float rotation, float angularVelocity, NetVector2 parentPos)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			// The row left somebody's inventory into the world: retire the local incarnation of its
			// carried row — a no-op unless one stands — and let the ordinary world path below materialize
			// a proper copy. Asked FIRST and by the MARKER, never through the lookup or the category: a
			// re-place of that object would drive an invisible, non-colliding, unsimulated copy with the
			// position stream, and the data may already hold the id as a world row by now, which ends the
			// category while every switch of the recipe stays on.
			_standing.Retire(itemId, "the row left the inventory into the world");

			var item = FindWorldItem(itemId);
			if (item == null) // Unity object — ==; we never had it (it was in the dropper's inventory)
			{
				_log.LogInformation("[ItemDrop] {Type} (id {ItemId}) not present — requesting materialization at ({X:F1},{Y:F1}), container {ContainerId}, parentPos ({PX:F1},{PY:F1}).",
					itemState.ItemId, itemId, pos.X, pos.Y, parentItemId, parentPos.X, parentPos.Y);
				_scene.SpawnWorldItem(new WorldItem(itemId, itemState, pos, vel, parentItemId, rotation, false, parentPos, angularVelocity));
			}
			else
			{
				if (item.TryGetComponent<ItemInstanceId>(out var identity) && identity.Launch is { } launch)
				{
					if (parentItemId == 0 && ItemWorldSync.IsStandaloneWorldItem(item)
						&& launch.Acknowledge(pos.X, pos.Y, vel.X, vel.Y, Environment.TickCount))
					{
						return;
					}
					identity.Launch = null;
				}
				_log.LogInformation("[ItemDrop] {Type} (id {ItemId}) present — re-placing at ({X:F1},{Y:F1}), container {ContainerId}.",
					itemState.ItemId, itemId, pos.X, pos.Y, parentItemId);
				item.transform.SetParent(null);
				item.transform.position = new Vector3(pos.X, pos.Y, 0f);
				item.transform.eulerAngles = new Vector3(0f, 0f, rotation);
				if (item.rb.bodyType != RigidbodyType2D.Static)
				{
					item.rb.velocity = new Vector2(vel.X, vel.Y);
					item.rb.angularVelocity = angularVelocity;
				}
				if (parentItemId != 0)
				{
					_scene.BindToContainer(item, parentItemId, parentPos);
				}
			}
		}
	}

	internal void RetireCommittedWorldCopy(ulong itemId) => OnRemoteItemDestroyed(itemId);

	private void OnRemoteItemDestroyed(ulong itemId)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			// A standing object is this side's incarnation of a CARRIED row: the destroy report is the
			// data saying that row is gone, so it is retired here rather than up to a second later on the
			// next snapshot. Asked FIRST and by the MARKER: the category would already have ended if the
			// data moved the id, and the object would then be left standing with the recipe's switches on.
			if (_standing.Retire(itemId, "the data destroyed the carried row"))
			{
				return;
			}

			var item = FindWorldItem(itemId);
			if (item == null) // Unity object — ==
			{
				return;
			}

			// A destroy report is a WORLD-item fact. A carried item or a remote
			// clone display proxy must never be killed by a remote destroy —
			// that is how a viewer's proxy destroy emptied the owner's real bag.
			if (!ItemWorldSync.IsWorldItem(item)) // Unity object — ==
			{
				_log.LogDebug("[ItemDestroy] {Type} (id {ItemId}) is not a world item — remote destroy ignored.",
					item.id, itemId);
				return;
			}

			_scene.KillRemoteItem(item);
		}
	}

	/// <summary>
	/// The host's authoritative item state arrived (our last action-report
	/// evidence diverged): apply the top-level state (condition/liquids/
	/// components), materialize contents missing on this side (with their
	/// instance ids — a corrected content must stay findable by id) and recurse
	/// into the contents already here. Slot is deliberately NOT applied: a
	/// guest's slot layout is its local fact (the host only records it), so the
	/// correction's slot would be stale by construction. Runs inside a
	/// RemoteApply scope like every remote application — the materialization's
	/// own hooks stay silent.
	/// </summary>
	private void OnItemCorrection(CharacterItemMsg item)
	{
		if (_guestCommands.DestroyOvertookCorrection(item.InstanceId, item.ItemId))
		{
			_log.LogDebug("[ItemCorrection] use reply preceded the pending removal of {InstanceId}.", item.InstanceId);
			return;
		}

		// A rejoining guest receives committed socket charge before the scene exists. The joint
		// reads the latest kernel value on attachment, so there is no scene object to update yet.
		if (!HarmonyTraverse.HasLiveWorld && _items.FindJudgedItem(item.InstanceId)?.Location.Socket is not null)
		{
			return;
		}

		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var target = FindWorldItem(item.InstanceId);
			if (target == null) // Unity object — ==
			{
				// The scene can exist before the checkpoint creates the socket's battery. Attachment reads its latest charge.
				if (_worldItemsPending() && _items.FindJudgedItem(item.InstanceId)?.Location.Socket is not null)
				{
					return;
				}

				_log.LogWarning("[ItemCorrection] {Type} (Instance {InstanceId}) not found locally — ignored.", item.ItemId, item.InstanceId);
				return;
			}

			if (target.id == item.ItemId && target.GetComponent<ItemInstanceId>()?.ExhaustedByUse == true
				&& ItemWorldSync.HasPendingConditionDestroy(target))
			{
				return;
			}

			// A standing object's contents live in the data, not under a Container: the shared recursive
			// apply would materialize each content as a real container child (its load guards included).
			// The materializer's own apply path keeps the incarnation flat.
			if (target.GetComponent<StandingItemObject>() != null) // Unity object — ==
			{
				_standing.ApplyCorrection(item);
				return;
			}

			RemoteItemSceneOps.ApplyAuthoritativeState(target, item);
			_log.LogInformation("[ItemCorrection] applied authoritative state to {Type} (Instance {InstanceId}).", item.ItemId, item.InstanceId);
		}
	}

	internal void DiscardUncommittedDrop(ulong itemId) => OnItemRejected(itemId, ItemRejectMsg.Reason.TrapDropUnaccounted);

	/// <summary>
	/// The host refused an item arbitration: UnknownItem — our pickup lost a
	/// race, take the item back out of the inventory to where it was picked up;
	/// BlockAlreadyBroken — a block-break drop of ours was refused (another
	/// report of the same break won first-writer-wins, or the block that break
	/// destroyed cannot produce that drop at all), destroy the local drops: they
	/// were never picked up, there is no ground position to roll back to. The
	/// second shape is refused PER DROP, so the rest of the break's set keeps its
	/// normal fate. TrapDropUnaccounted — a destructive entity event's drop of ours
	/// was refused (no table of the entities this host's own application destroyed
	/// or damaged can account for it); the drop was never picked up either, so it
	/// takes the same destroy-the-local-copy fate per drop.
	/// </summary>
	private void OnItemRejected(ulong itemId, ItemRejectMsg.Reason reason)
	{
		if (reason == ItemRejectMsg.Reason.NoPickup)
		{
			return;
		}
		if (reason == ItemRejectMsg.Reason.BlockAlreadyBroken)
		{
			// A refused break drop leaves the outstanding break-drop set whatever
			// the local scene holds: the host will never accept it, so re-reporting
			// the break would only repeat the refusal every window and park a cap
			// slot. This runs BEFORE the scene lookup on purpose — an item already
			// gone (the host's refusal can arrive after this side's own cleanup)
			// must still leave the set. It is also a Runtime call outside the
			// remote-apply scope below: the scope silences the scene's local-report
			// hooks, and this touches no scene.
			_world.BlockReports.ForgetBreakDrop(itemId);
		}
		if (reason is ItemRejectMsg.Reason.TrapDropUnaccounted or ItemRejectMsg.Reason.BlockAlreadyBroken
			&& _items.FindJudgedItem(itemId) is not null)
		{
			return;
		}

		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var item = FindWorldItem(itemId);
			if (item == null) // Unity object — ==
			{
				return;
			}

			if (reason is ItemRejectMsg.Reason.BlockAlreadyBroken or ItemRejectMsg.Reason.TrapDropUnaccounted)
			{
				_scene.KillRemoteItem(item);
				_log.LogInformation("[ItemReject] refused drop {ItemId} ({Type}) — destroying the local copy ({Reason}).", itemId, item.id, reason);
			}
			else
			{
				RollbackPickup(item, itemId);
			}
		}
	}

	/// <summary>
	/// A refused pickup or a lost race — the item leaves the inventory back
	/// into the world, at the position it was picked up from.
	/// </summary>
	private void RollbackPickup(Item item, ulong itemId)
	{
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
		if (body != null && body.HoldingItem(item)) // Unity object — ==
		{
			body.DropItem(item);
		}
		else if (item.transform.parent != null)
		{
			item.transform.SetParent(null); // mid-drag or inside a container — free it
			item.rb.simulated = true;
		}

		var marker = item.GetComponent<ItemInstanceId>();
		if (marker != null && marker.Id == itemId && marker.PickupOrigin is { } origin)
		{
			item.transform.position = origin;
			marker.PickupOrigin = null;
		}
	}

	/// <summary>
	/// Scene primitives moved to <see cref="RemoteItemSceneOps"/>; these narrow
	/// delegations keep the external surface used by the reconcile/cook/position
	/// domains stable while this coordinator keeps message routing and rollback.
	/// </summary>
	internal void KillRemoteItem(Item item) => _scene.KillRemoteItem(item);

	internal void SpawnWorldItem(WorldItem w) => _scene.SpawnWorldItem(w);

	internal static Item? FindWorldItem(ulong itemId) => RemoteItemSceneOps.FindWorldItem(itemId);

	internal static Item? FindExistingAt(NetVector2 pos, string itemId) => RemoteItemSceneOps.FindExistingAt(pos, itemId);
}
