using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The world entity channel: the entity-event (trap/mechanism) message plumbing
/// plus the one-shot trap consumption registry — extracted from WorldService
/// (the 600-line gate) so the world domain stays one responsibility:
/// WorldService owns the world-defining state, this owns the entity-event
/// channel and the trap/opened/health/layout registries. Same star shape as
/// everything else: report up (guest → host), the host applies to its own
/// world and relays (BroadcastExcept — the source already applied locally).
/// The runtime entity-CREATION channel (report/relay plus its E3 recovery) is
/// its own responsibility in <see cref="RuntimeEntityChannel"/>.
/// </summary>
public sealed class EntityEventChannel(ISessionControl session, PacketSender sender, TrapConsumptionRegistry trapConsumption, TrapStateRegistry trapState, OpenedEntityRegistry openedEntities, BuildingEntityHealthRegistry buildingEntityHealth, TrapLayoutRegistry trapLayout, RuntimeEntityChannel creations)
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly TrapConsumptionRegistry _trapConsumption = trapConsumption;
	private readonly TrapStateRegistry _trapState = trapState;
	private readonly OpenedEntityRegistry _openedEntities = openedEntities;
	private readonly BuildingEntityHealthRegistry _buildingEntityHealth = buildingEntityHealth;
	private readonly TrapLayoutRegistry _trapLayout = trapLayout;

	// ---- World entity events (traps/mechanisms) ----

	/// <summary>An entity event arrived — the receiver applies it (host: to its own world; guest: replay).</summary>
	public event Action<ulong, EntityEventMsg>? EntityEventReceived;

	public void FireEntityEventReceived(ulong sender, EntityEventMsg msg)
	{
		if (msg.Kind != EntityEventKind.GroundGlassConsumed || creations.TryConsumeGroundGlass(msg, sender))
		{
			EntityEventReceived?.Invoke(sender, msg);
		}
	}

	/// <summary>
	/// A guest reports a local trigger to the host. The host broadcasts its own
	/// triggers only after accepting all of their facts, including any drops.
	/// </summary>
	public bool SendEntityEvent(EntityEventMsg msg, float? buildingHealth = null)
	{
		if (!_session.SessionActive || (msg.Kind == EntityEventKind.MineExploded && _session.Role != SessionRole.Host)
			|| !EntityEventProfiles.ValidLaunch(msg, _session.Role == SessionRole.Host))
		{
			return false;
		}

		if (msg.Kind == EntityEventKind.GroundGlassConsumed)
		{
			return buildingHealth is null && creations.TryConsumeGroundGlass(msg);
		}

		if (EntityEventProfiles.IsCrystalContact(msg.Kind))
		{
			return _session.Role == SessionRole.Guest && EntityEventProfiles.ValidCrystalContact(msg)
				&& _sender.TrySend(_session.HostSteamId, NetMsg.EntityEvent, msg);
		}

		if (msg.Kind == EntityEventKind.BatteryInserted)
		{
			return _session.Role == SessionRole.Guest && BatteryChargerAuthority.ValidIntent(msg)
				&& _sender.TrySend(_session.HostSteamId, NetMsg.EntityEvent, msg);
		}

		if (msg.Kind == EntityEventKind.ScrapEaterProgress)
		{
			return _session.Role == SessionRole.Guest && ScrapPayment.ReadIntent(msg) is not null
				&& _sender.TrySend(_session.HostSteamId, NetMsg.EntityEvent, msg);
		}

		if (msg.Kind == EntityEventKind.DrillPodRepaired)
		{
			return _session.Role == SessionRole.Guest && msg.RepairKitId != 0
				&& _sender.TrySend(_session.HostSteamId, NetMsg.EntityEvent, msg);
		}

		if (_session.Role == SessionRole.Host)
		{
			// The host already applied the trigger locally. Record the whole
			// trap trigger as ONE atomic kernel batch HERE: the host is not in
			// its own presence table, so its broadcast never comes back through
			// EntityEventHandler, and the remote-report path only records
			// guest-triggered events. Without this a late joiner never learns
			// host-triggered consumptions (mine, spike, mimic, ...). The
			// composite also advances the trap state machine in the same batch.
			var committed = _trapState.ReportBatch(msg.Kind, msg.Position.X, msg.Position.Y, msg.Extra, buildingHealth, null, msg.Drops, _session.LocalSteamId, msg.CreationKey, msg.ExactPlacement);
			if (!committed)
			{
				return false;
			}

			_session.Broadcast(NetMsg.EntityEvent, Presentation(msg));
		}
		else
		{
			return _sender.TrySend(_session.HostSteamId, NetMsg.EntityEvent, msg);
		}

		return true;
	}

	/// <summary>Host only: relay an accepted entity event to the other members (source excluded — it already applied locally).</summary>
	public void BroadcastEntityEvent(ulong excludeSteamId, EntityEventMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_session.BroadcastExcept(excludeSteamId, NetMsg.EntityEvent, Presentation(msg));
	}

	// Only the committed batch creates items. The effect may arrive after the items have moved.
	private static EntityEventMsg Presentation(EntityEventMsg msg) => msg.Drops.Count == 0 ? msg : new()
	{
		Kind = msg.Kind,
		Position = msg.Position,
		BlastPoint = msg.BlastPoint,
		Extra = msg.Extra,
		Generation = msg.Generation,
		ExactPlacement = msg.ExactPlacement,
		CreationKey = msg.CreationKey,
	};

	// ---- Player-item explosions (dynamite — local compute → report → host applies → relay) ----

	/// <summary>A player-item explosion arrived — the receiver applies it (host: to its own world; guest: replay).</summary>
	public event Action<ulong, ulong, NetVector2>? DynamiteExplosionReceived;

	public void FireDynamiteExplosionReceived(ulong sender, ulong itemInstanceId, NetVector2 position) =>
		DynamiteExplosionReceived?.Invoke(sender, itemInstanceId, position);

	/// <summary>
	/// Report a locally-detonated dynamite: guest → host as a report, host →
	/// broadcast to all synced members. Same star shape as SendEntityEvent:
	/// the trigger side already ran the native explosion, the host applies the
	/// explosion to its own world and relays, and the peers replay the
	/// body/visual segment. The item id is the one-shot identity for duplicate
	/// suppression on every receiving side.
	/// </summary>
	public void SendDynamiteExplosion(ulong itemInstanceId, NetVector2 position)
	{
		if (!_session.SessionActive)
		{
			return;
		}

		var msg = new DynamiteExplosionMsg
		{
			ItemInstanceId = itemInstanceId,
			Position = new NetVector2Msg(position.X, position.Y),
		};

		if (_session.Role == SessionRole.Host)
		{
			_session.Broadcast(NetMsg.DynamiteExplosion, msg);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.DynamiteExplosion, msg);
		}
	}

	/// <summary>Host only: relay an accepted player-item explosion to the other members (source excluded — it already applied locally).</summary>
	public void BroadcastDynamiteExplosion(ulong excludeSteamId, ulong itemInstanceId, NetVector2 position)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		var msg = new DynamiteExplosionMsg
		{
			ItemInstanceId = itemInstanceId,
			Position = new NetVector2Msg(position.X, position.Y),
		};

		_session.BroadcastExcept(excludeSteamId, NetMsg.DynamiteExplosion, msg);
	}

	// ---- Player world-blood decals (one-shot transient presentation) ----

	/// <summary>A world-blood decal arrived — the receiver replays it (host: after a guest report; guest: the host's relay).</summary>
	public event Action<ulong, WorldBloodSpawnMsg>? WorldBloodSpawnReceived;

	public void FireWorldBloodSpawnReceived(ulong sender, WorldBloodSpawnMsg msg) =>
		WorldBloodSpawnReceived?.Invoke(sender, msg);

	/// <summary>
	/// Report a locally-spawned world-blood decal: guest → host as a report,
	/// host → broadcast to all synced members. Same star shape as the dynamite
	/// explosion: the triggering player's own client already spawned the decal
	/// locally; the host replays it on its own world and relays to the other
	/// members (source excluded). One decal = one message; the decal is
	/// transient and has no snapshot fallback.
	/// </summary>
	public void SendWorldBloodSpawn(WorldBloodSpawnMsg msg)
	{
		if (!_session.SessionActive)
		{
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			_session.Broadcast(NetMsg.WorldBloodSpawn, msg);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.WorldBloodSpawn, msg);
		}
	}

	/// <summary>Host only: relay an accepted world-blood decal to the other members (source excluded — it already spawned locally).</summary>
	public void BroadcastWorldBloodSpawn(ulong excludeSteamId, WorldBloodSpawnMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_session.BroadcastExcept(excludeSteamId, NetMsg.WorldBloodSpawn, msg);
	}

	// ---- World fluid grid (host authority, #129) ----

	/// <summary>Host only: stream an absolute RLE fluid-grid region to one member (the host simulates the world fluid alone; the guest applies it onto its local grid and the game's own renderer draws it). Unreliable: every region is an absolute overwrite, so a lost one is healed by the next (a reliable stream would queue the newest snapshot behind retransmissions — head-of-line blocking).</summary>
	public void SendFluidRegion(ulong targetSteamId, FluidRegionMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_sender.Send(targetSteamId, NetMsg.FluidRegion, msg, reliable: false);
	}

	/// <summary>Guest: the host's fluid region arrived — apply it onto the local grid.</summary>
	public event Action<FluidRegionMsg>? FluidRegionReceived;

	public void FireFluidRegionReceived(FluidRegionMsg msg) => FluidRegionReceived?.Invoke(msg);

	/// <summary>
	/// Report a locally-performed fluid interaction (drinking — the cell was
	/// consumed): guest → host as a report (the host executes on its own grid —
	/// the authority — and relays), host → broadcast to all synced members.
	/// Same shape as SendEntityEvent.
	/// </summary>
	public void SendFluidInteraction(FluidInteractionMsg msg)
	{
		if (!_session.SessionActive)
		{
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			_session.Broadcast(NetMsg.FluidInteraction, msg);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.FluidInteraction, msg);
		}
	}

	/// <summary>Host only: relay an executed fluid interaction to the other members (source excluded — it already applied locally).</summary>
	public void BroadcastFluidInteraction(ulong excludeSteamId, FluidInteractionMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_session.BroadcastExcept(excludeSteamId, NetMsg.FluidInteraction, msg);
	}

	/// <summary>A fluid interaction arrived — the receiver applies it (host: to its own grid, then relays; guest: clear the cell).</summary>
	public event Action<ulong, FluidInteractionMsg>? FluidInteractionReceived;

	public void FireFluidInteractionReceived(ulong sender, FluidInteractionMsg msg) => FluidInteractionReceived?.Invoke(sender, msg);

	// ---- Fluid presentation (host authority, transient water push / sound) ----

	/// <summary>Host only: send one transient fluid-presentation event (water
	/// push / waterflow sound) to one member. Reliable: a lost push would make
	/// the guest miss a local-body physics effect that the next streamed grid
	/// snapshot cannot heal (the grid is the authority, not the push).</summary>
	public void SendFluidPresentation(ulong targetSteamId, FluidPresentationMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_sender.Send(targetSteamId, NetMsg.FluidPresentation, msg, reliable: true);
	}

	/// <summary>Guest: the host's fluid-presentation event arrived — replay the
	/// transient water push / waterflow sound.</summary>
	public event Action<FluidPresentationMsg>? FluidPresentationReceived;

	public void FireFluidPresentationReceived(FluidPresentationMsg msg) => FluidPresentationReceived?.Invoke(msg);

	// ---- One-shot trap consumptions (kernel facts) ----

	/// <summary>Host only: record a one-shot trap consumption (position-keyed; Extra rides along for progress-carrying events).</summary>
	public void ReportTrapConsumed(EntityEventKind kind, float x, float y, byte extra) => _trapConsumption.Report(kind, x, y, extra);

	/// <summary>Host only: record a stateful trap edge into the kernel trap state machine.</summary>
	public void ReportTrapState(EntityEventKind kind, float x, float y, byte extra) => _trapState.Report(kind, x, y, extra);

	/// <summary>
	/// Host only: record a live trap trigger as one atomic kernel batch. The
	/// batch carries the one-shot consumption (when applicable), the trap
	/// state-machine transition (when the kind has a state profile), and an
	/// optional destroyed-building health observation together.
	/// </summary>
	public bool ReportTrapEvent(EntityEventKind kind, float x, float y, byte extra, float? buildingHealth = null, IReadOnlyList<BuildingEntityHealthEntryMsg>? additionalHealth = null, IReadOnlyList<TrapDropEntryMsg>? drops = null, ulong? dropActor = null) => _trapState.ReportBatch(kind, x, y, extra, buildingHealth, additionalHealth, drops, dropActor);

	/// <summary>Host only: a new world layer is generating — the consumptions start empty again.</summary>
	public void ResetConsumptions() => _trapConsumption.Reset();

	// ---- Opened lockable entities (kernel facts) ----
	internal OpenedEntityRegistry Opened => _openedEntities;

	/// <summary>Host only: record the first open of this specific building.</summary>
	public bool ReportOpenedEntity(EntityPosition target) => _openedEntities.Report(target);

	/// <summary>Host only: a new world layer is generating — the opens start empty again.</summary>
	public void ResetOpenedEntities() => _openedEntities.Reset();

	// ---- Damaged building entities (kernel facts) ----

	/// <summary>Host only: record a damaged building entity's current health at a world position.</summary>
	public void ReportBuildingEntityHealth(float x, float y, float health, EntityPosition? target = null) => _buildingEntityHealth.Report(x, y, health, target);

	/// <summary>Host only: a new world layer is generating — the health records start empty again.</summary>
	public void ResetBuildingEntityHealth() => _buildingEntityHealth.Reset();

	// ---- Trap layout (host authority — the generated trap entities' positions) ----

	/// <summary>Host only: record one generated trap entity (the adapter's scanner reports it on the generation-finished edge) with its runtime-creation identity when the host's copy carries one.</summary>
	public void ReportTrapLayout(EntityEventKind kind, float x, float y, string prefabName, RuntimeEntityKeyMsg? creationKey = null) => _trapLayout.Report(kind, x, y, prefabName, creationKey);

	/// <summary>Host only: replace the whole trap-layout table with a fresh scan of the live scene (the in-session repair re-derives it before sending). Returns false when the empty-scan fail-safe refused it.</summary>
	public bool ReplaceTrapLayout(IReadOnlyList<TrapLayoutEntryMsg> entries) => _trapLayout.Replace(entries);

	/// <summary>Host only: send the layout to one member (on its world entry, or on the in-session repair).</summary>
	public void SendTrapLayoutSnapshot(ulong targetSteamId) => _trapLayout.SendSnapshot(targetSteamId);

	/// <summary>Host only: a new world layer is generating — the layout starts empty again.</summary>
	public void ResetTrapLayouts() => _trapLayout.Reset();

	/// <summary>Guest: the host's trap layout arrived — align the local world (materialize missing, destroy surplus).</summary>
	public event Action<IReadOnlyList<TrapLayoutEntryMsg>>? TrapLayoutReceived;

	/// <summary>
	/// Guest: the host's trap layout arrived — refused WHOLE when it belongs to
	/// another world/layer generation (its entries are positions of generated
	/// entities, so materializing them would place the previous layer's traps in
	/// this one). The verdict is the layout's own
	/// (<see cref="TrapLayoutRegistry.IsStale"/>), so the send and the refusal
	/// read one identity.
	/// </summary>
	public void FireTrapLayoutReceived(ulong sender, WorldGenerationMsg? generation, IReadOnlyList<TrapLayoutEntryMsg> entries)
	{
		if (_trapLayout.IsStale(generation, sender))
		{
			return;
		}

		TrapLayoutReceived?.Invoke(entries);
	}
}
