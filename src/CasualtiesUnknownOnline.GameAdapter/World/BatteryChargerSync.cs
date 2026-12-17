using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Only the host admits an insertion. Live committed facts drive the native one-shot effects.</summary>
internal sealed class BatteryChargerSync(IWorldControl world, ISessionControl session, ItemKernelAuthority kernel,
	BatteryChargerAuthority authority, CloneFactTable clones, CarriedInventoryReporter carried, GuestCommandReconciliation guestCommands)
{
	private readonly BatteryChargerBindings _bindings = new();
	private readonly Dictionary<(float X, float Y), ulong> _autoPickup = [];
	private bool Ready => session.SessionActive && session.LocalInWorld && HarmonyTraverse.HasLiveWorld
		&& WorldGeneration.world.worldExists && !HarmonyTraverse.IsRegenerating();

	internal void Bind()
	{
		kernel.BatchCommitted += OnCommitted;
		kernel.BatchApplied += OnCommitted;
		kernel.CheckpointRestored += Restore;
	}

	internal void Unbind()
	{
		kernel.BatchCommitted -= OnCommitted;
		kernel.BatchApplied -= OnCommitted;
		kernel.CheckpointRestored -= Restore;
		Reset();
	}

	internal void Reset()
	{
		authority.CancelPickup();
		ClearProjection();
	}

	private void ClearProjection()
	{
		_autoPickup.Clear();
		_bindings.Clear();
	}

	internal void OnStarted(BatteryRecharger charger)
	{
		// Runtime creations can arrive after the last entry replay. Starting a station never replays the reward.
		var pos = charger.transform.position;
		if (Ready && authority.GiftClaimed(pos.x, pos.y) && Find(pos.x, pos.y) == charger)
		{
			TrapStateActions.ApplyBattery(charger);
		}
	}

	internal bool HandleUse(BatteryRecharger charger)
	{
		authority.CancelPickup();
		if (!session.SessionActive)
		{
			return false;
		}

		var camera = PlayerCamera.main;
		if (!Ready || camera == null || camera.body == null || world.CurrentGeneration is not { } generation)
		{
			return true;
		}

		var item = camera.body.GetItem(camera.body.handSlot);
		if (item == null || item.Stats is not BatteryInfo)
		{
			return true;
		}

		var pos = charger.transform.position;
		var request = new EntityEventMsg
		{
			Kind = EntityEventKind.BatteryInserted,
			BatteryItemId = ItemInstanceId.Read(item),
			Generation = generation,
			Position = new NetVector2Msg(pos.x, pos.y),
			ExactPlacement = true,
		};
		if (session.Role == SessionRole.Guest && guestCommands.PendingPickupOperation(request.BatteryItemId) is { } operation)
		{
			authority.WaitForPickup(operation, request);
			return true;
		}

		request.BatteryItemId = carried.EnsureRegistered(item, kernel);
		request.BatteryRevision = authority.RegisteredRevision(request.BatteryItemId);
		if (request.BatteryRevision == 0)
		{
			return true;
		}
		if (session.Role == SessionRole.Host)
		{
			Receive(session.LocalSteamId, request);
		}
		else
		{
			world.SendEntityEvent(request);
		}

		return true;
	}

	internal void Receive(ulong sender, EntityEventMsg msg)
	{
		if (session.Role != SessionRole.Host || !Ready || !BatteryChargerAuthority.ValidIntent(msg)
			|| (sender != session.LocalSteamId && (!session.TryGetMember(sender, out var member) || !member.Handshaken || !member.InWorld))
			|| world.CurrentGeneration is not { } generation
			|| WorldReportGeneration.Relate(new WorldReportGeneration(generation.RunEpoch, generation.LayerIndex), msg.Generation) != WorldGenerationRelation.Current)
		{
			return;
		}

		var charger = Find(msg.Position.X, msg.Position.Y);
		if (charger == null || charger.targets is not { Length: 2 } || charger.targets[0] == null || charger.targets[1] == null)
		{
			return;
		}

		var left = charger.targets[0].position;
		var right = charger.targets[1].position;
		authority.TryInsert(sender, msg, new NetVector2(left.x, left.y), new NetVector2(right.x, right.y),
			static id => Item.GlobalItems.TryGetValue(id, out var info) && info is BatteryInfo);
	}

	internal void Reconcile(BatteryRecharger charger)
	{
		if (!Ready)
		{
			return;
		}

		_bindings.Reconcile(charger, kernel);
		if (_autoPickup.Count == 0)
		{
			return;
		}

		// The host projects the spawned world item after BatchCommitted. Pick it up only once,
		// from the normal scene update, so the pickup reports against an already published id.
		var pos = charger.transform.position;
		if (_autoPickup.Remove((pos.x, pos.y), out var id) && PlayerCamera.main != null && PlayerCamera.main.body != null
			&& kernel.FindItem(id) is { Revision: 1, Location.Kind: ItemLocationKind.World }
			&& ItemInstanceId.TryFindItem(id, out var gift) && gift.transform.parent == null && !ItemWorldSync.IsDisplayProxy(gift))
		{
			PlayerCamera.main.body.AutoPickUpItem(gift);
		}
	}

	internal void RecordCharge(BatteryRecharger charger)
	{
		if (session.Role == SessionRole.Host && session.LocalInWorld)
		{
			_bindings.RecordCharge(charger, authority);
		}
	}

	private void Restore(GameCheckpoint checkpoint)
	{
		authority.ReconcilePickup(checkpoint, guestCommands);
		ClearProjection();
		foreach (var row in checkpoint.Items)
		{
			if (row.Location.Socket is { } socket)
			{
				_bindings.Set(socket, row.Identity.InstanceId);
				clones.RemoveCarriedItem(row.Identity.InstanceId);
			}
		}
	}

	private void OnCommitted(CommittedBatch batch)
	{
		if (authority.Awaits(batch))
		{
			var body = Ready && PlayerCamera.main != null ? PlayerCamera.main.body : null;
			var item = body != null ? body.GetItem(body.handSlot) : null;
			var held = item != null && item.Stats is BatteryInfo ? ItemInstanceId.Read(item) : 0;
			if (authority.CompletePickup(batch, held, world.CurrentGeneration) is { } request
				&& Find(request.Position.X, request.Position.Y) != null)
			{
				world.SendEntityEvent(request);
			}
		}

		BatterySocket? inserted = null;
		ulong gift = 0;
		foreach (var fact in batch.Events)
		{
			switch (fact)
			{
				case WorldItemsResetEvent:
					Reset();
					break;
				case ItemDestroyedEvent destroyed:
					_bindings.Remove(destroyed.Identity.InstanceId);
					break;
				case ItemRelocatedEvent { NewLocation.Socket: { } socket } moved:
					inserted = socket;
					_bindings.Set(socket, moved.Identity.InstanceId);
					clones.RetireCarriedItem(batch.Actor.Value, moved.Identity.InstanceId);
					if (Ready && batch.Actor.Value == session.LocalSteamId && ItemInstanceId.TryFindItem(moved.Identity.InstanceId, out var local)
						&& !ItemWorldSync.IsDisplayProxy(local))
					{
						BatteryChargerBindings.Release(local);
					}
					break;
				case ItemRelocatedEvent { OldLocation.Socket: { } old } removed:
					_bindings.Remove(removed.Identity.InstanceId);
					if (Ready)
					{
						Sound.Play("batteryinsert", new Vector2(old.X, old.Y), false, true, null, 1f, 1f, false, false);
					}
					break;
				case ItemSpawnedEvent { Identity.DefinitionId: "mp3player" } spawned:
					gift = spawned.Identity.InstanceId;
					break;
			}
		}

		if (inserted is not { } station || !Ready)
		{
			return;
		}

		var charger = Find(station.X, station.Y);
		if (charger == null)
		{
			return;
		}

		TrapStateActions.ApplyBattery(charger);
		Sound.Play("batteryinsert", charger.transform.position, false, true, null, 1f, 1f, false, false);
		if (gift != 0 && batch.Actor.Value == session.LocalSteamId)
		{
			_autoPickup[(station.X, station.Y)] = gift;
			charger.GetComponent<Talker>().Talk(Locale.GetOther("rechargingstationcheer"), null, false, false);
		}
	}

	internal static BatteryRecharger? Find(float x, float y)
	{
		BatteryRecharger? result = null;
		foreach (var charger in Object.FindObjectsOfType<BatteryRecharger>(true))
		{
			var pos = charger.transform.position;
			if (pos.x != x || pos.y != y)
			{
				continue;
			}

			if (result != null)
			{
				return null;
			}
			result = charger;
		}

		return result;
	}
}
