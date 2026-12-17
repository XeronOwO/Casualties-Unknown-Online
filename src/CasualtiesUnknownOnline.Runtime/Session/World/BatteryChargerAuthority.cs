using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Time;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>The item location owns occupancy. Only the first-gift latch outlives the battery.</summary>
public sealed class BatteryChargerAuthority(ISessionControl session, ItemKernelAuthority kernel, ITimeSource time, Func<ulong> allocateId)
{
	private (ulong Operation, EntityEventMsg Request)? _pending;

	internal void CancelPickup() => _pending = null;

	internal void WaitForPickup(ulong operation, EntityEventMsg request) => _pending = (operation, request);

	internal bool Awaits(CommittedBatch batch) => _pending?.Operation == batch.OperationId.Value;

	// A repair can arrive while the guest's pickup is still on its way to the host.
	internal void ReconcilePickup(GameCheckpoint checkpoint, GuestCommandReconciliation commands)
	{
		if (_pending is not { } pending)
		{
			return;
		}

		var generation = new WorldReportGeneration(checkpoint.RunEpoch.Value, checkpoint.Run?.LayerIndex ?? 0);
		if (WorldReportGeneration.Relate(generation, pending.Request.Generation) != WorldGenerationRelation.Current
			|| commands.PendingPickupOperation(pending.Request.BatteryItemId) != pending.Operation)
		{
			CancelPickup();
		}
	}

	// The initial spawn and the pickup are different revisions. Only the matching pickup can supply the hand revision.
	internal EntityEventMsg? CompletePickup(CommittedBatch batch, ulong heldId, WorldGenerationMsg? current)
	{
		if (_pending is not { } pending || batch.OperationId.Value != pending.Operation)
		{
			return null;
		}

		_pending = null;
		var request = pending.Request;
		if (session.Role != SessionRole.Guest || !session.SessionActive || batch.Actor.Value != session.LocalSteamId
			|| heldId == 0 || request.BatteryItemId != heldId || current == null
			|| WorldReportGeneration.Relate(new WorldReportGeneration(current.RunEpoch, current.LayerIndex), request.Generation) != WorldGenerationRelation.Current)
		{
			return null;
		}

		foreach (var fact in batch.Events)
		{
			if (fact is ItemRelocatedEvent moved && moved.Identity.InstanceId == heldId
				&& moved.NewLocation == ItemLocation.Carried(batch.Actor) && moved.NewRevision == RegisteredRevision(heldId))
			{
				request.BatteryRevision = moved.NewRevision;
				return request;
			}
		}

		return null;
	}

	// BatteryRecharger.OnUse calls UnloadBattery(true). Persist that state even when the live recipient is gone.
	private static readonly ItemData EmptyPlayer = ItemData.Empty with
	{
		Components =
		[
			new ItemComponentState("BatteryItem",
			[
				new ItemComponentField("batteryType", ItemComponentFieldKind.String, 0f, 0, false, "", []),
				new ItemComponentField("maxCharge", ItemComponentFieldKind.Float, 0f, 0, false, "", []),
				new ItemComponentField("batteryWasFavourited", ItemComponentFieldKind.Bool, 0f, 0, false, "", []),
			]),
		],
	};

	public static bool ValidIntent(EntityEventMsg msg) => msg.Kind == EntityEventKind.BatteryInserted
		&& msg.BatteryItemId != 0 && msg.BatteryRevision != 0 && msg.Generation is not null
		&& msg.ExactPlacement && msg.Position is { } pos && float.IsFinite(pos.X) && float.IsFinite(pos.Y)
		&& msg.Extra == 0 && msg.Drops is { Count: 0 } && msg.CreationKey is null
		&& msg.RepairKitId == 0 && msg.ScrapItemId == 0 && msg.ScrapAmount == 0f && msg.ElapsedSeconds == 0;

	/// <summary>A station can appear after checkpoint replay, including after both batteries were removed.</summary>
	public bool GiftClaimed(float x, float y)
	{
		if (kernel.QueryWorldEntities() is not { } entities)
		{
			return false;
		}

		foreach (var fact in entities.Consumptions)
		{
			if (fact.Kind == (int)EntityEventKind.BatteryInserted && fact.Position.Placement == (x, y)
				&& EntityEventProfiles.ValidConsumption(fact))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>A guest's first carried registration precedes the intent on the same reliable channel.</summary>
	public ulong RegisteredRevision(ulong id)
	{
		if (id == 0 || !session.SessionActive)
		{
			return 0;
		}

		if (kernel.FindItem(id) is not { } row)
		{
			return session.Role == SessionRole.Guest ? 1ul : 0ul;
		}

		return row.Location == ItemLocation.Carried(new ActorId(session.LocalSteamId)) ? row.Revision : 0;
	}

	public bool TryInsert(ulong sender, EntityEventMsg msg, NetVector2 left, NetVector2 right, Predicate<string> isBattery)
	{
		var actor = new ActorId(sender);
		if (session.Role != SessionRole.Host || sender == 0 || !ValidIntent(msg)
			|| kernel.FindItem(msg.BatteryItemId) is not { } item || item.Revision != msg.BatteryRevision
			|| item.Location != ItemLocation.Carried(actor) || !isBattery(item.Identity.DefinitionId))
		{
			return false;
		}

		var x = msg.Position.X;
		var y = msg.Position.Y;
		var occupied = 0;
		foreach (var row in kernel.QueryItems().Values)
		{
			if (row.Location.Socket is { } bound && bound.X == x && bound.Y == y)
			{
				occupied |= 1 << bound.Slot;
			}
		}

		var slot = occupied == 1 ? 1 : 0;
		var target = slot == 0 ? left : right;
		if (occupied == 3 || !float.IsFinite(target.X) || !float.IsFinite(target.Y))
		{
			return false;
		}

		var epoch = kernel.CurrentRunEpoch;
		var location = ItemLocation.World(target.X, target.Y) with { Socket = new BatterySocket(x, y, slot) };
		var commands = new List<GameCommand>
		{
			new DropItemCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly, msg.BatteryItemId,
				location, item.Revision, item.Data with { SlotIndex = -1 }),
		};
		var station = EntityPosition.FromPlacement(x, y);
		if (kernel.QueryWorldEntities()?.HasConsumption(station, (int)EntityEventKind.BatteryInserted) != true)
		{
			var giftId = allocateId();
			if (giftId == 0)
			{
				return false;
			}

			commands.Add(new RecordTrapConsumedCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
				station, (int)EntityEventKind.BatteryInserted, (byte)slot, time.NowMs));
			commands.Add(new SpawnItemCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
				new ItemIdentity(giftId, "mp3player"), ItemLocation.World(x, y), 0, EmptyPlayer));
		}

		var batch = new CompositeGameCommand(kernel.NextOperationId(), actor, epoch, AuthorityKind.HostOnly, commands);
		return kernel.TryExecuteCommand(batch, sender, out _, out _);
	}

	/// <summary>Commit native progress at percentage boundaries and full charge, never one batch per frame.</summary>
	public bool RecordCharge(ulong id, BatterySocket socket, float charge)
	{
		if (session.Role != SessionRole.Host || !float.IsFinite(charge) || charge is < 0 or > 1
			|| kernel.FindItem(id) is not { } item || item.Location.Socket != socket
			|| (int)(charge * 100) == (int)(item.Data.Condition * 100))
		{
			return false;
		}

		var host = session.LocalSteamId;
		var update = new UpdateItemStateCommand(kernel.NextOperationId(), new ActorId(host), kernel.CurrentRunEpoch,
			AuthorityKind.HostOnly, id, item.Data with { Condition = charge }, item.Revision);
		return kernel.TryExecuteCommand(update, host, out _, out _);
	}
}
