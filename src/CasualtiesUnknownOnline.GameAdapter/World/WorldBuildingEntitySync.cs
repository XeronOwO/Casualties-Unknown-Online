using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.GameAdapter.Items;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The building-entity half of the world-event domain: damage and open reports
/// (live star relay) and the checkpoint projection for opened entities and
/// building-entity health. Split out of <see cref="WorldEventSync"/> as its own
/// top-level responsibility — the block/keypad/earthquake domain stays in
/// WorldEventSync, and this class owns only the BuildingEntity
/// application/report paths.
/// </summary>
internal sealed class WorldBuildingEntitySync(
	ISessionControl session,
	IWorldControl world,
	OperationTrace trace,
	ILogger<WorldEventSync> log)
{
	private readonly ISessionControl _session = session;
	private readonly IWorldControl _world = world;
	private readonly OperationTrace _trace = trace;
	private readonly ILogger<WorldEventSync> _log = log;
	private readonly Dictionary<EntityPosition, float> _pendingHealth = [];
	private (ulong Run, int Layer)? _pendingGeneration;

	/// <summary>True while a remote world mutation is being applied — the local-report hooks must stay silent (call identity lives in CallContext, not bools).</summary>
	private bool IsRemoteApply => CallContext.IsWithin(CallContext.Origin.RemoteApply);

	/// <summary>
	/// Called from the Body.Attack patch after the local attack damaged a
	/// building entity (Body.cs:1946 — the only player-vs-entity damage write,
	/// which otherwise stays local and the peer's copy of the entity never
	/// loses health). Runtime buildings and movable stock mounts carry their
	/// original identity so a different live transform can receive the hit.
	/// <paramref name="playHitFlash"/> is true only for a Body.Attack melee hit;
	/// the receiver replays the native red HitFlash alongside the hitSound.
	/// </summary>
	internal void OnBuildingEntityDamaged(BuildingEntity entity, float damage, bool playHitSound = true, bool playHitFlash = false)
	{
		if (IsRemoteApply || !_session.SessionActive)
		{
			return;
		}

		var pos = entity.transform.position;
		var target = BuildingEntityLookup.StableAddress(entity);
		var health = target is null ? entity.health : ClosedHealth(entity);
		var reportedDamage = target is null ? damage : damage * HealthScale(entity);
		_world.SendBuildingEntityDamaged(new NetVector2(pos.x, pos.y), reportedDamage, playHitSound, playHitFlash, target, health);
		if (!TrapBuildingHealthScope.TryAdd(entity, pos.x, pos.y, health, target))
		{
			_world.ReportBuildingEntityHealth(pos.x, pos.y, health, target);
		}

		_trace.End(_trace.NextOperationId(), 0, "OnBuildingEntityDamaged", "Committed(1)", "EntityDamage");
	}

	/// <summary>
	/// A building entity was damaged. Resolve its stable address when supplied,
	/// or use the native point lookup for older and unkeyed reports. A death
	/// applied here is a remote
	/// death: the attacker's side rolls and reports the drops (local compute —
	/// the entity's health is written on both sides, so both reach zero; only
	/// the attacker rolls), so this side is marked with RemoteEntityDeath and
	/// BuildingEntityCheckDamagePatch suppresses the roll — it only removes the
	/// entity. Attack damage replays the entity's own hitSound; silent damage
	/// sources (cactus collision self-damage) pass playHitSound = false because
	/// the trigger side never played the entity hitSound.
	/// </summary>
	internal void OnRemoteBuildingEntityDamaged(BuildingEntityDamagedMsg message)
	{
		var pos = message.Position.ToNetVector2();
		var target = message.Target is { } wire ? KernelDomainWireMapper.FromWireEntityPosition(wire) : (EntityPosition?)null;
		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		var entity = target is { } identity ? BuildingEntityLookup.ByAddress(identity) : AtLivePosition(pos);
		if (entity == null) // Unity object — ==
		{
			if (target is { } pending && message.Health is { } expected && QueueHealth(pending, expected))
			{
				return;
			}

			_log.LogWarning("Building entity damage at {Pos} — target {Target} could not be resolved.", pos, target);
			return;
		}

		if (target is { } resolved)
		{
			_pendingHealth.Remove(resolved);
		}

		var scale = target is null ? 1f : HealthScale(entity);
		var health = message.Health is { } committed ? committed / scale : entity.health - message.Damage / scale;
		SetRemoteHealth(entity, health, replayAnimalDeath: true);
		if (message.PlayHitSound)
		{
			Sound.Play(entity.hitSound, entity.transform.position, false, true, null, 1f, 1f, false, false);
		}
		if (message.PlayHitFlash)
		{
			ReplayHitFlash(entity);
		}

		var reportedHealth = target is null ? entity.health : ClosedHealth(entity);
		if (_session.Role == SessionRole.Host && target is not null)
		{
			message.Health = reportedHealth;
		}
		_world.ReportBuildingEntityHealth(pos.X, pos.Y, reportedHealth, target);
	}

	private static BuildingEntity? AtLivePosition(NetVector2 position)
	{
		var hit = Physics2D.OverlapPoint(new Vector2(position.X, position.Y));
		return hit != null ? hit.GetComponent<BuildingEntity>() : null; // Unity object — ==
	}

	internal static float ClosedHealth(BuildingEntity entity) => entity.health < 0.5f ? 0f : entity.health * HealthScale(entity);

	private static float HealthScale(BuildingEntity entity) =>
		entity.TryGetComponent<LaserDroneScript>(out var drone) && drone.open ? 2f : 1f;

	private static void SetRemoteHealth(BuildingEntity entity, float health, bool replayAnimalDeath)
	{
		if (health < 0.5f)
		{
			RemoteEntityDeath.Mark(entity, replayAnimalDeath);
		}

		entity.health = health;
	}

	internal void OnBuildingStarted(BuildingEntity entity)
	{
		if (_pendingHealth.Count == 0)
		{
			return;
		}

		RefreshPendingGeneration();
		if (BuildingEntityLookup.StableAddress(entity) is { } target && _pendingHealth.TryGetValue(target, out var health))
		{
			_pendingHealth.Remove(target);
			using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
			SetRemoteHealth(entity, health / HealthScale(entity), replayAnimalDeath: false);
		}
	}

	internal void ResetPendingHealth()
	{
		_pendingHealth.Clear();
		_pendingGeneration = null;
	}

	private void RefreshPendingGeneration()
	{
		(ulong Run, int Layer)? generation = _world.CurrentGeneration is { } stamp ? (stamp.RunEpoch, stamp.LayerIndex) : null;
		if (_pendingGeneration != generation)
		{
			_pendingHealth.Clear();
			_pendingGeneration = generation;
		}
	}

	private bool QueueHealth(EntityPosition target, float health)
	{
		RefreshPendingGeneration();
		if (_session.Role != SessionRole.Guest || _pendingGeneration is null)
		{
			return false;
		}

		_pendingHealth[target] = health;
		return true;
	}

	/// <summary>
	/// Replays the exact red HitFlash Body.Attack spawns when it hits a
	/// BuildingEntity (Body.cs:1948-1951): same sprite, position, rotation,
	/// parent follow and red color through the game's own
	/// <c>WorldGeneration.CreateHitFlash</c> entry. If the entity has no
	/// SpriteRenderer (or the world is not ready), the one-shot is skipped with
	/// a debug log; it has no persistent state to heal.
	/// </summary>
	private void ReplayHitFlash(BuildingEntity entity)
	{
		if (WorldGeneration.world == null || !entity.TryGetComponent(out SpriteRenderer spriteRenderer)) // Unity object — ==
		{
			_log.LogDebug("[BuildingHitFlash] replay skipped — no world or no SpriteRenderer at ({X:F1},{Y:F1}).",
				entity.transform.position.x, entity.transform.position.y);
			return;
		}

		if (spriteRenderer.sprite == null) // Unity object — ==
		{
			_log.LogDebug("[BuildingHitFlash] replay skipped — entity sprite is null at ({X:F1},{Y:F1}).",
				entity.transform.position.x, entity.transform.position.y);
			return;
		}

		WorldGeneration.world.CreateHitFlash(
			spriteRenderer.sprite,
			entity.transform.position,
			entity.transform.rotation,
			Color.red,
			entity.transform);
		// Information on the replay, Debug on everything else: this line is the only evidence that a client which did not swing
		// actually replayed the attacker's red flash, and a melee hit is at most a few per second (the walk-in-the-way case).
		_log.LogInformation("[BuildingHitFlash] replayed red hit flash at ({X:F1},{Y:F1}).",
			entity.transform.position.x, entity.transform.position.y);
	}

	/// <summary>
	/// Called from the Openable/lockpick/keypad patches after a lockable entity
	/// was opened locally (all three paths write health = 0 directly) — report
	/// it, position-keyed like the entity damage.
	/// </summary>
	internal void OnBuildingEntityOpened(BuildingEntity entity)
	{
		if (IsRemoteApply || !_session.SessionActive)
		{
			return;
		}

		var pos = entity.transform.position;
		_world.SendBuildingEntityOpened(new NetVector2(pos.x, pos.y));
		_world.ReportBuildingEntityHealth(pos.x, pos.y, entity.health); // an open is health = 0 — the snapshot covers it too
		_trace.End(_trace.NextOperationId(), 0, "OnBuildingEntityOpened", "Committed(1)", "Open");
	}

	/// <summary>
	/// A lockable entity was opened — apply the open (health = 0) to the entity
	/// at the reported position. Like the damage path, a death applied here is
	/// REMOTE: the opener's side rolls and reports the drops, this side is
	/// marked and BuildingEntityCheckDamagePatch only removes the entity.
	///
	/// Returns whether the live world had an entity there: a restored cut's rows
	/// are counted (a missing entity is divergence the restore report names), and
	/// the live relay ignores the value.
	/// </summary>
	internal bool OnRemoteBuildingEntityOpened(NetVector2 pos)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var hit = Physics2D.OverlapPoint(new Vector2(pos.X, pos.Y));
			var entity = hit != null ? hit.GetComponent<BuildingEntity>() : null; // Unity object — ==
			if (entity == null)
			{
				// An opened fact whose lockable the regenerated layer does not have is
				// satisfied, not refused: an opened lockable leaves the live layer (batch
				// 20261107-v read `entity-probe-at` found:false at the opened position), so
				// "gone" IS the opened state. The live relay ignores this return; the
				// restore's account reads it.
				_log.LogInformation("Building entity open at {Pos} — no entity there (already gone); the opened fact is satisfied.", pos);
				return true;
			}

			RemoteEntityDeath.Mark(entity, replayAnimalDeath: true);
			entity.health = 0f;
			_world.ReportBuildingEntityHealth(pos.X, pos.Y, 0f); // host-only — the opened state is part of the late-joiner history
			return true;
		}
	}

	/// <summary>
	/// The restored checkpoint's opened-entities facts arrived — apply every
	/// open through the SAME application as the live relay (health = 0 + the
	/// remote-death mark). Idempotent by construction: an already-open entity's
	/// health is 0 again. The count is what the restore's live-write account
	/// names: an entity the regenerated layer does not have is a refused row, and the
	/// rows run through the Runtime's per-row containment
	/// (<see cref="ContainedRowLoop"/>), so a row that reaches an engine call this
	/// copy cannot serve costs ITSELF instead of the rows behind it.
	/// </summary>
	internal LiveWorldWriteOutcome OnOpenedEntitiesProjected(IReadOnlyList<NetVector2Msg> positions)
	{
		var outcome = ContainedRowLoop.Run(
			positions,
			pos => OnRemoteBuildingEntityOpened(new NetVector2(pos.X, pos.Y)),
			pos => $"({pos.X:F1},{pos.Y:F1})",
			_log,
			"restored opened-entity");

		_log.LogInformation("Opened-entities checkpoint projection applied ({Applied}/{Total} positions).", outcome.Applied, positions.Count);
		return outcome;
	}

	/// <summary>
	/// The restored checkpoint's building-entity health facts arrived — apply
	/// every entry through the SAME semantic as the live relay: write the
	/// host's current health, and mark a death applied here as remote so this
	/// side never rolls a second set of drops. Idempotent by construction:
	/// writing the same health again is a no-op. The count is what the restore's
	/// live-write account names: an entity the regenerated layer does not have is
	/// a refused row, and the rows run through the Runtime's per-row containment
	/// (<see cref="ContainedRowLoop"/>), so a row that reaches an engine call this
	/// copy cannot serve costs ITSELF instead of the rows behind it.
	/// </summary>
	internal LiveWorldWriteOutcome OnBuildingHealthProjected(IReadOnlyList<BuildingEntityHealthEntryMsg> entries)
	{
		var outcome = ContainedRowLoop.Run(
			entries,
			ApplyRemoteBuildingEntityHealth,
			entry => $"({entry.X:F1},{entry.Y:F1})",
			_log,
			"restored building-entity health");

		_log.LogInformation("Building-entity health checkpoint projection applied ({Applied}/{Total} entities).", outcome.Applied, entries.Count);
		return outcome;
	}

	private bool ApplyRemoteBuildingEntityHealth(BuildingEntityHealthEntryMsg entry)
	{
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var (x, y, health) = (entry.X, entry.Y, entry.Health);
			if (entry.Target is { } wire)
			{
				var target = KernelDomainWireMapper.FromWireEntityPosition(wire);
				var mounted = BuildingEntityLookup.ByAddress(target);
				if (mounted == null) // Unity object — ==
				{
					return QueueHealth(target, health) || health == 0f;
				}

				_pendingHealth.Remove(target);
				SetRemoteHealth(mounted, health / HealthScale(mounted), replayAnimalDeath: false);
				return true;
			}

			var entity = BuildingEntityLookup.At(x, y);
			if (entity == null)
			{
				// A DESTROYED fact whose building the regenerated layer does not have is satisfied,
				// not refused: the damage the player did was that the building is gone (batch
				// 20261108-s2: a blast destroyed buildings, the cut carried their health-0 rows, and
				// each was counted as a refused row — the restore then reported INCOMPLETE at error
				// level for a world state that was exactly right).
				if (health < 0.5f)
				{
					_log.LogInformation("Building-entity health at ({X}, {Y}) is {Health} and no entity stands there; the destroyed fact is satisfied.", x, y, health);
					return true;
				}

				if (BuildingEntityLookup.AnyWithin(x, y, BuildingEntityLookup.NeighbourhoodRadius))
				{
					// The layer HAS this area (a building of it stands nearby) yet the row's own building
					// is missing: the support-loss fell landed after the cut, and the regenerated world
					// derives the building from the same block state, so it cannot stand there. Recording
					// it destroyed is what the live world shows; refusing it marked the whole restore
					// incomplete for a fact the archive cannot restore (2026-11-18: one refusal in five
					// fresh focused runs, the nearest other building 9.3 m away).
					_log.LogInformation(
						"Building-entity health snapshot at ({X}, {Y}) names a building the regenerated layer does not have while its neighbourhood does; the row is recorded destroyed. {Nearest}.",
						x, y, BuildingEntityLookup.Nearest(x, y));
					return true;
				}

				_log.LogWarning(
					"Building-entity health snapshot at ({X}, {Y}) — no entity there and no building within {Radius} m; the layer has not produced that area. {Nearest}.",
					x, y, BuildingEntityLookup.NeighbourhoodRadius, BuildingEntityLookup.Nearest(x, y));
				return false;
			}

			SetRemoteHealth(entity, health, replayAnimalDeath: false);
			return true;
		}
	}

	/// <summary>
	/// Marks every <see cref="BuildingEntity"/> that lost its support block
	/// through a REMOTE air-write as a remote death. This side must not roll
	/// its own drop set: the breaker's side is the single drop owner and the
	/// building-death drops ride that side's <see cref="BlockDamagedMsg"/>.
	/// <para>
	/// The RETURN is what lets the HOST bound those reported drops. The table is
	/// per-prefab Inspector data on a live component and the entity is destroyed by
	/// its own next <c>Update</c>, so this call — made while the entity still
	/// exists, from whichever path first learns the support block is gone — is the
	/// capture point; the caller records what it returns beside the break it belongs
	/// to.
	/// </para>
	/// <para>
	/// The table is read for EVERY building standing on the cell, marked or not, and
	/// the marker only decides whether THIS call marks the death. The two answer
	/// different questions: the marker says who applies the death (whichever path
	/// learned of it first), while the rows answer what a building at this cell could
	/// have dropped — which is the breaker's own roll, and it happened even when a
	/// relayed attack had already marked the entity earlier in the same frame. Skipping
	/// a marked entity's table left the cell's row set empty and refused every building
	/// drop the report carried.
	/// </para>
	/// <para>
	/// The rows are the UNION over the entities that lost support here, not one set
	/// per entity: the report does not say which of them dropped what (a drop is
	/// position-keyed by a transform position, which is not an identity two peers
	/// agree on), so per-entity attribution would need a key the message does not
	/// carry. A GUEST ignores the return — it never judges a report.
	/// </para>
	/// </summary>
	internal IReadOnlyList<DropBound> MarkSupportLossRemote(Vector2Int blockCell)
	{
		List<DropBound>? rows = null;
		var captured = 0;
		var marked = 0;
		if (WorldGeneration.world == null) // Unity object — ==
		{
			return [];
		}

		foreach (var building in Object.FindObjectsOfType<BuildingEntity>())
		{
			if (!building.requireGround || building.blockPlacedOn != blockCell) // Unity object — ==
			{
				continue;
			}

			rows ??= [];
			rows.AddRange(GameBuildingDropTable.ForEntity(building));
			captured++;
			if (building.GetComponent<RemoteEntityDeath>() != null) // Unity object — ==
			{
				continue;
			}

			RemoteEntityDeath.Mark(building, replayAnimalDeath: false);
			marked++;
			_log.LogInformation("[BuildingSupport] marked remote death for requireGround building at ({X},{Y}) — whichever write brought the cell here, this client's own line says which.",
				building.transform.position.x, building.transform.position.y);
		}

		if (captured == 0)
		{
			return [];
		}

		_log.LogInformation("[BuildingSupport] captured {RowCount} drop row(s) from {Count} building(s) losing support at cell ({CellX},{CellY}) — {Marked} were still unmarked and were marked here; the host judges a break report for that cell against its own.",
			rows!.Count, captured, blockCell.x, blockCell.y, marked);
		return rows;
	}

}
