using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The entity-event domain (traps/mechanisms, #123): ONE coordinator owning the
/// trigger → report → host-apply → relay → replay chain. The Harmony trap
/// patches are thin adapters — they observe a trap's own trigger transition
/// and call the bridge's OnTrapTriggered, never any domain logic. Events are
/// position-keyed: world entities are generated deterministically on both
/// sides, so the trap's transform position IS its identity (same pattern as
/// the building-entity damage/open events).
/// </summary>
internal sealed class EntityEventSync(IWorldControl world, ISessionControl session, TrapEffectApplier applier, TrapVisualReplay replay, WorldEntityKernelProjection kernelProjection, TrapDropPendingState pendingDrops, ItemApplication itemApplication, TrapDropBoundJudge dropBound, FanBladeSync fanBlades, DrillPodRepairSync drillPodRepair, ScrapEaterSync scrapEater, BatteryChargerSync chargers, ILogger<EntityEventSync> log)
{
	private readonly IWorldControl _world = world;
	private readonly ISessionControl _session = session;
	private readonly TrapEffectApplier _applier = applier;
	private readonly TrapVisualReplay _replay = replay;
	private readonly WorldEntityKernelProjection _kernelProjection = kernelProjection;
	private readonly TrapDropPendingState _pendingDrops = pendingDrops;
	private readonly ItemApplication _itemApplication = itemApplication;
	private readonly TrapDropBoundJudge _dropBound = dropBound;
	private readonly ILogger<EntityEventSync> _log = log;
	private (WorldGenerationMsg Generation, IReadOnlyList<EntityEventMsg> Rows)? _pendingTrapSnapshot;

	internal void BindToSession()
	{
		drillPodRepair.Bind();
		scrapEater.Bind();
		chargers.Bind();
		_world.EntityEventReceived += OnRemoteEntityEvent;
		_kernelProjection.TrapSnapshotProjected += OnTrapSnapshotProjected;
	}

	internal void Unbind()
	{
		drillPodRepair.Unbind();
		scrapEater.Unbind();
		chargers.Unbind();
		_world.EntityEventReceived -= OnRemoteEntityEvent;
		_kernelProjection.TrapSnapshotProjected -= OnTrapSnapshotProjected;
		ResetPendingTrapSnapshot();
		fanBlades.Reset();
	}

	/// <summary>
	/// Guest checkpoints can arrive before the native world exists. Keep the
	/// latest rows for the committed generation until its scene can apply them.
	/// </summary>
	private void OnTrapSnapshotProjected(IReadOnlyList<EntityEventMsg> consumed)
	{
		if (CanApplyTrapSnapshot())
		{
			ResetPendingTrapSnapshot();
			OnTrapStateProjected(consumed);
			return;
		}

		if (_world.CurrentGeneration is { } generation)
		{
			_pendingTrapSnapshot = (generation, consumed);
		}
	}

	internal void ResetPendingTrapSnapshot() => _pendingTrapSnapshot = null;

	internal void ApplyPendingTrapSnapshot(bool enteringWorld)
	{
		if ((_pendingTrapSnapshot is null && !scrapEater.WaitingForWorld) || enteringWorld || !CanApplyTrapSnapshot())
		{
			return;
		}

		if (scrapEater.WaitingForWorld)
		{
			scrapEater.OnWorldReady();
		}

		if (_pendingTrapSnapshot is not { } pending)
		{
			return;
		}

		ResetPendingTrapSnapshot();
		if (_session.SessionActive && _world.CurrentGeneration is { } current && current.RunEpoch == pending.Generation.RunEpoch
			&& current.LayerIndex == pending.Generation.LayerIndex)
		{
			OnTrapStateProjected(pending.Rows);
		}
	}

	private bool CanApplyTrapSnapshot() =>
		_session.LocalInWorld && WorldGeneration.world != null && !HarmonyTraverse.IsGenerating(); // Unity object — ==

	/// <summary>
	/// Patch-bridge entry: a trap fired locally (the patch verified the trigger
	/// transition). The full local effect already ran (original game behaviour —
	/// local compute); the event now travels: guest → host report (the host
	/// applies it to its own world and relays), host → broadcast. A RemoteApply
	/// replay must never re-report.
	/// </summary>
	internal void OnTrapTriggered(EntityEventKind kind, Vector2 position, byte extra)
	{
		if (CallContext.IsWithin(CallContext.Origin.RemoteApply) || !_session.SessionActive)
		{
			return;
		}

		if (TrapDamageProfiles.IsDestructive(kind))
		{
			// Wait for the local BuildingEntity.CheckDamage death branch and the
			// next-frame Item.Start to fold the drops into the same event.
			_pendingDrops.Enter(kind, position.x, position.y, extra, Time.frameCount);
			_log.LogInformation("[TrapDropPending] kind={Kind} pos=({X:F1},{Y:F1}) held for drop collection.",
				kind, position.x, position.y);
			return;
		}

		_log.LogInformation("[TrapEvent] kind={Kind} pos=({X:F1},{Y:F1}) origin={Origin}.",
			kind, position.x, position.y, _session.Role == SessionRole.Host ? "HostApply" : "Report");
		if (!_world.SendEntityEvent(new EntityEventMsg
		{
			Kind = kind,
			Position = new NetVector2Msg(position.x, position.y),
			Extra = extra,
		}))
		{
			_log.LogWarning("[TrapEvent] local {Kind} at {Position} already ran but was not published.", kind, position);
		}
	}

	/// <summary>
	/// Frame-end flush: sends every destructive trap event whose drops had a
	/// chance to be collected. On the host this commits the atomic kernel
	/// composite directly; on a guest it reports the event + drops to the host.
	/// </summary>
	internal void FlushPendingDrops()
	{
		if (!_pendingDrops.TryFlush(Time.frameCount, out var events))
		{
			return;
		}

		foreach (var msg in events)
		{
			var pos = msg.Position.ToNetVector2();
			var health = ReadDestroyedTrapHealth(msg.Kind, new Vector2(pos.X, pos.Y));
			_log.LogInformation("[TrapDropFlush] kind={Kind} pos=({X:F1},{Y:F1}) drops={Count}.",
				msg.Kind, pos.X, pos.Y, msg.Drops.Count);
			if (!_world.SendEntityEvent(msg, health))
			{
				_log.LogWarning("[TrapDropFlush] local {Kind} at ({X:F1},{Y:F1}) already ran but was not published with its {Count} drop(s).",
					msg.Kind, pos.X, pos.Y, msg.Drops.Count);
			}
		}
	}

	private void OnRemoteEntityEvent(ulong sender, EntityEventMsg msg)
	{
		if (msg.Kind == EntityEventKind.ScrapEaterProgress)
		{
			scrapEater.Receive(sender, msg);
			return;
		}

		if (msg.Kind == EntityEventKind.BatteryInserted)
		{
			chargers.Receive(sender, msg);
			return;
		}

		if (msg.Kind == EntityEventKind.DrillPodRepaired)
		{
			drillPodRepair.Receive(sender, msg);
			return;
		}

		if (msg.Kind == EntityEventKind.FanBladesChanged)
		{
			fanBlades.Receive(sender, msg); // scrap is entirely projected from the atomic kernel batch
			return;
		}

		var pos = msg.Position.ToNetVector2();
		if (_session.Role == SessionRole.Host)
		{
			_log.LogInformation("[TrapEvent] kind={Kind} pos=({X:F1},{Y:F1}) origin=Report from {Sender}.",
				msg.Kind, pos.X, pos.Y, sender);

			var position = new Vector2(pos.X, pos.Y);
			var destructive = TrapDamageProfiles.IsDestructive(msg.Kind);
			IReadOnlyList<BuildingEntityHealthEntryMsg>? additionalHealth = null;
			IReadOnlyList<DropBound> bounds = [];
			if (destructive)
			{
				// Only this family needs a pre-commit native apply. Read the trap's own
				// table before it dies; exclude that same entity from the scope's rows.
				// Native damage and independent terrain messages cannot be rolled back.
				var trapEntity = TrapEffectApplier.FindTrap<BuildingEntity>(position);
				var trapRows = trapEntity != null ? GameBuildingDropTable.ForEntity(trapEntity) : []; // Unity object — ==
				using var scope = TrapBuildingHealthScope.Begin(trapEntity, _log);
				_applier.ApplyEvent(msg.Kind, position, msg.Extra);

				// A mine this blast drove below its firing line would chain on its OWN OnDestroy, after this scope has
				// closed, so its victims would be neither captured nor marked and the host would roll a set for a death
				// the member's client already rolled. Firing it here keeps the chain inside the same capture.
				_ = ChainedBlastReplay.Replay(scope.Damaged, _log);

				if (scope.Entries.Count > 0)
				{
					additionalHealth = [.. scope.Entries];
				}

				if (msg.Drops is { Count: > 0 })
				{
					bounds = [.. trapRows, .. scope.DropRows];
				}
			}

			// The judge also answers claims on kinds that cannot carry drops.
			var acceptedDrops = _dropBound.Bound(sender, msg.Kind, position, bounds, msg.Drops);
			msg.Drops = acceptedDrops is null ? [] : [.. acceptedDrops];
			if (!TrapEventRelay.TryRelay(_world, sender, msg,
				() => _applier.ApplyEvent(msg.Kind, position, msg.Extra), _itemApplication.ApplyTrapDropPresentation,
				ReadDestroyedTrapHealth(msg.Kind, position), additionalHealth))
			{
				_log.LogWarning("[TrapEvent] {Kind} at {Position} from {Sender} refused; no relay or drop presentation. Native host effect already ran: {PreApplied}.",
					msg.Kind, position, sender, destructive);
			}
		}
		else
		{
			// The host's relay — replay the event: pure visual + real-body
			// effects + entity consumption + the drop initial presentation.
			// RemoteApply: the replay must never re-report (the trap patches
			// check the origin).
			using (CallContext.Enter(CallContext.Origin.RemoteApply))
			{
				_log.LogInformation("[TrapEvent] kind={Kind} pos=({X:F1},{Y:F1}) origin=Replay.", msg.Kind, pos.X, pos.Y);
				_replay.Replay(msg.Kind, new Vector2(pos.X, pos.Y), msg.Extra);
				_itemApplication.ApplyTrapDropPresentation(msg.Drops);
			}
		}
	}

	/// <summary>
	/// The restored trap facts arrived (the guest's checkpoint projection, or the
	/// host's restored cut at the world-entry seam): consume every one-shot
	/// consumption against the local deterministic world — the entity is found by
	/// its position key (the regenerated world has the identical entities), its
	/// state machine runs (the consumption markers make the replay idempotent — a
	/// duplicate entry is dropped by the per-entity guard). RemoteApply: the replays
	/// must never re-report (the trap patches check the origin).
	///
	/// Returns how many rows reached the live world: a row whose entity the
	/// regenerated layer does not have is a REFUSED row, which the restore's
	/// live-write account names. The rows run through the Runtime's per-row
	/// containment (<see cref="ContainedRowLoop"/>), so a row that reaches an engine
	/// call this copy cannot serve costs ITSELF — named at error level with its kind
	/// and position — instead of every row behind it.
	/// </summary>
	internal LiveWorldWriteOutcome OnTrapStateProjected(IReadOnlyList<EntityEventMsg> consumed)
	{
		_log.LogInformation("[TrapCheckpoint] projected {Count} consumed.", consumed.Count);
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			return ContainedRowLoop.Run(
				consumed,
				msg =>
				{
					if (msg.Kind == EntityEventKind.ScrapEaterProgress)
					{
						return scrapEater.Restore(msg);
					}

					if (msg.Kind == EntityEventKind.DrillPodRepaired)
					{
						return drillPodRepair.Restore(msg);
					}

					if (msg.Kind == EntityEventKind.FanBladesChanged)
					{
						return fanBlades.Replay(msg, liveEvent: false);
					}

					var pos = msg.Position.ToNetVector2();
					if (_replay.Replay(msg.Kind, new Vector2(pos.X, pos.Y), msg.Extra, msg.ElapsedSeconds, liveEvent: false, exactPlacement: msg.ExactPlacement))
					{
						return true;
					}

					return false;
				},
				msg => $"{msg.Kind} at ({msg.Position.X:F1},{msg.Position.Y:F1})",
				_log,
				"restored trap");
		}
	}

	/// <summary>
	/// Returns the destroyed trap entity's post-trigger building health for the
	/// destructive trap kinds whose host application writes health = 0. Other
	/// kinds return null because they do not have a deterministic health fact to
	/// fold into the atomic trigger batch.
	/// </summary>
	private float? ReadDestroyedTrapHealth(EntityEventKind kind, Vector2 position)
	{
		if (!TrapDamageProfiles.IsDestructive(kind))
		{
			return null;
		}

		var hit = Physics2D.OverlapPoint(position);
		var building = hit != null ? hit.GetComponent<BuildingEntity>() : null; // Unity object — ==
		return building != null && building.health <= 0.5f ? building.health : null; // Unity object — ==
	}
}
