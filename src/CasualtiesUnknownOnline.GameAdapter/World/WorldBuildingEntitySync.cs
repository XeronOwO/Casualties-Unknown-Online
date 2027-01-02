using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using HarmonyLib;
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
	ItemKernelAuthority kernel,
	EnemySyncCoordinator enemies,
	ItemIdAllocator itemIds,
	ItemApplication itemApplication,
	OperationTrace trace,
	ILogger<WorldEventSync> log)
{
	private readonly ISessionControl _session = session;
	private readonly IWorldControl _world = world;
	private readonly OperationTrace _trace = trace;
	private readonly ILogger<WorldEventSync> _log = log;
	private readonly Dictionary<EntityPosition, (float Health, bool Open, bool Snapshot)> _pendingHealth = [];
	private (ulong Run, int Layer)? _pendingGeneration;

	/// <summary>True while a remote world mutation is being applied — the local-report hooks must stay silent (call identity lives in CallContext, not bools).</summary>
	private bool IsRemoteApply => CallContext.IsWithin(CallContext.Origin.RemoteApply);

	/// <summary>
	/// Local melee, gunfire and hazards report the actual health loss.
	/// Runtime buildings and movable stock mounts carry their
	/// original identity so a different live transform can receive the hit.
	/// <paramref name="playHitFlash"/> is true only for a Body.Attack melee hit;
	/// the receiver replays the native red HitFlash alongside the hitSound.
	/// </summary>
	internal void OnBuildingEntityDamaged(BuildingEntity entity, float damage, bool playHitSound, bool playHitFlash, SawContact contact)
	{
		if (IsRemoteApply || !_session.SessionActive)
		{
			return;
		}

		var pos = entity.transform.position;
		if (entity.animal)
		{
			// Health belongs to the roster even when the native object also has a creation stamp.
			TrapBuildingHealthScope.CollectDrops(entity);
			if (enemies.TryGetHostEnemyId(entity, out var id))
			{
				_world.SendBuildingEntityDamaged(new NetVector2(pos.x, pos.y), damage, playHitSound, playHitFlash,
					health: ClosedHealth(entity), enemyId: id);
			}
			return;
		}

		var target = BuildingEntityLookup.StableAddress(entity);
		var health = target is null ? entity.health : ClosedHealth(entity);
		var reportedDamage = target is null ? damage : damage * HealthScale(entity);
		_world.SendBuildingEntityDamaged(new NetVector2(pos.x, pos.y), reportedDamage, playHitSound, playHitFlash, target, health, contact);
		if (!TrapBuildingHealthScope.TryAdd(entity, pos.x, pos.y, health, target))
		{
			_world.ReportBuildingEntityHealth(pos.x, pos.y, health, target);
		}

		_trace.End(_trace.NextOperationId(), 0, "OnBuildingEntityDamaged", "Committed(1)", "EntityDamage");
	}

	/// <summary>
	/// A building entity was damaged. Resolve its stable address when supplied,
	/// or use the native point lookup for an unmounted target. A death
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
		if (message.EnemyId is { } enemyId)
		{
			var animal = enemies.FindEntityById(enemyId.ToNetworkEntityId());
			if (animal == null || !animal.animal || animal.health < 0.5f) // Unity object — ==
			{
				return;
			}
			if (_session.Role == SessionRole.Host)
			{
				// The attacker's local AnimalHit cannot stun a guard running on the host.
				// Keep the local kill attribution and combat music with the attacker.
				if (message.Damage > 0f && animal.TryGetComponent<GuardScript>(out var guard))
				{
					var camera = PlayerCamera.main;
					if (camera != null)
					{
						var previous = camera.threatMusicTime;
						guard.AnimalHit(message.Damage);
						camera.threatMusicTime = previous;
					}
				}
				SetRemoteHealth(animal, animal.health - message.Damage, replayAnimalDeath: true);
				message.Health = ClosedHealth(animal);
			}
			else if (message.Health == 0f)
			{
				// The state stream owns live health. A lethal event may arrive before roster removal.
				SetRemoteHealth(animal, 0f, replayAnimalDeath: true);
			}
			ReplayHit(animal, message);
			return;
		}
		var entity = target is { } identity ? BuildingEntityLookup.ByAddress(identity) : AtLivePosition(pos);
		if (entity != null && entity.animal) // Unity object — ==
		{
			return;
		}
		if (entity == null) // Unity object — ==
		{
			if (target is { } pending && message.Health is { } expected && QueueHealth(pending, expected))
			{
				return;
			}

			if (target is { } removed && kernel.QueryWorldEntities()?.BuildingHealth
				.Any(fact => fact.Position == removed && fact.Health == 0f) == true)
			{
				_log.LogDebug("A hit arrived after the destruction of {Target}.", removed);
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
		var health = message.Health is { } committed ? committed / scale
			: message.Contact == SawContact.Body ? (entity.health - 10f) * 0.25f
			: entity.health - message.Damage / scale;
		SetRemoteHealth(entity, health, replayAnimalDeath: true);
		if (message.Contact != SawContact.None && entity.TryGetComponent<SawbladeScript>(out var blade))
		{
			var body = message.Contact == SawContact.Body;
			if (body)
			{
				SawLimbCooldown(blade) = 0.35f;
				blade.GetComponent<SpriteRenderer>().sprite = blade.sawBloody;
			}
			Sound.Play("Saw", entity.transform.position, body, true, null, 1f, 1f, false, false);
		}
		ReplayHit(entity, message);

		var reportedHealth = target is null ? entity.health : ClosedHealth(entity);
		if (_session.Role == SessionRole.Host && target is not null)
		{
			message.Health = reportedHealth;
		}
		_world.ReportBuildingEntityHealth(pos.X, pos.Y, reportedHealth, target);
	}

	private void ReplayHit(BuildingEntity entity, BuildingEntityDamagedMsg message)
	{
		if (message.PlayHitSound && CharacterSoundSync.ContactGain(entity.transform.position) is > 0f and var gain)
		{
			Sound.Play(entity.hitSound, entity.transform.position, false, true, null, gain, 1f, false, false);
		}
		if (message.PlayHitFlash)
		{
			ReplayHitFlash(entity);
		}
	}

	private static readonly AccessTools.FieldRef<SawbladeScript, float> SawLimbCooldown =
		AccessTools.FieldRefAccess<SawbladeScript, float>("limbCooldown");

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
		if (_pendingHealth.Count == 0 || entity.animal)
		{
			return;
		}

		RefreshPendingGeneration();
		if (BuildingEntityLookup.StableAddress(entity) is { } target && _pendingHealth.Remove(target, out var pending)
			&& (!pending.Open || entity.TryGetComponent<Openable>(out _)))
		{
			using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
			using var snapshot = pending.Snapshot ? CallContext.Enter(CallContext.Origin.WorldSnapshot) : null;
			SetRemoteHealth(entity, pending.Health / HealthScale(entity), replayAnimalDeath: false);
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

	private bool QueueHealth(EntityPosition target, float health, bool open = false)
	{
		RefreshPendingGeneration();
		if (_session.Role != SessionRole.Guest || _pendingGeneration is null)
		{
			return false;
		}

		if (!_pendingHealth.TryGetValue(target, out var previous) || (!previous.Open && (previous.Health > 0f || open)))
		{
			// A late Start must retain the source of the write after the projection scope closes.
			_pendingHealth[target] = (health, open, CallContext.IsWithin(CallContext.Origin.WorldSnapshot));
		}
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
	/// All three native paths set health to zero. Only the opener rolls the drops.
	/// </summary>
	internal void OnBuildingEntityOpened(EntityPosition target, IReadOnlyList<Item> items)
	{
		var drops = new List<TrapDropEntryMsg>(items.Count);
		foreach (var item in items)
		{
			if (item == null || item.transform.parent != null)
			{
				continue;
			}
			var id = itemIds.EnsureId(item);
			if (id != 0)
			{
				item.GetComponent<ItemInstanceId>().RemoteSpawnFrame = Time.frameCount;
				drops.Add(item.GetComponent<BuildingDeathDropOrigin>().Capture(item, id, item.GetComponent<FreshItemDrop>() != null));
			}
		}

		var accepted = _world.SendBuildingEntityOpened(target, drops);
		if (!accepted)
		{
			foreach (var drop in drops)
			{
				itemApplication.DiscardUncommittedDrop(drop.ItemId);
			}
		}
		_trace.End(_trace.NextOperationId(), 0, "OnBuildingEntityOpened", accepted ? "Submitted" : "Rejected", "Open");
	}

	internal static bool CanOpen(EntityPosition target, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		var entity = BuildingEntityLookup.ByAddress(target);
		return entity != null && entity.health >= 0.5f && !entity.indestructible && entity.TryGetComponent<Openable>(out _)
			&& (drops.Count == 0 || !DropBoundPolicy.JudgeBuildingDrops(GameBuildingDropTable.ForEntity(entity), drops).AnyRefused);
	}

	internal bool OnRemoteBuildingEntityOpened(EntityPosition target) => ApplyOpen(target, restoring: false);

	private bool ApplyOpen(EntityPosition target, bool restoring)
	{
		if (!target.IsBuildingAddress())
		{
			return false;
		}

		var entity = BuildingEntityLookup.ByAddress(target);
		if (entity == null) // Unity object — ==
		{
			// Only a guest can receive a committed open before Start. A missing host target
			// satisfies a restore but cannot authorize a new guest report.
			return QueueHealth(target, 0f, open: true) || restoring;
		}

		if (!entity.TryGetComponent<Openable>(out _))
		{
			return false;
		}

		_pendingHealth.Remove(target);
		if (entity.health < 0.5f)
		{
			return restoring;
		}

		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		SetRemoteHealth(entity, 0f, replayAnimalDeath: false);
		return true;
	}

	internal LiveWorldWriteOutcome OnOpenedEntitiesProjected(IReadOnlyList<OpenedEntityFact> positions)
	{
		using var snapshot = CallContext.Enter(CallContext.Origin.WorldSnapshot);
		var outcome = ContainedRowLoop.Run(
			positions,
			fact => ApplyOpen(fact.Position, restoring: true),
			fact => fact.Position.ToString(),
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
		using var snapshot = CallContext.Enter(CallContext.Origin.WorldSnapshot);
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
	/// per-prefab Inspector data on a live component. Capture before SetBlock invokes
	/// CheckSeating. A marker also covers buildings that check on becoming visible.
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

		foreach (var building in WorldSceneBatch.Buildings())
		{
			if (building == null || !building.requireGround || building.blockPlacedOn != blockCell) // Unity object — ==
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
