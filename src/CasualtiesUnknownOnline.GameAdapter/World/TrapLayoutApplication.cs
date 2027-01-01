using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Guest side: the host's trap layout arrived — align the local world: the
/// missing entries materialize from the host's prefab names (a structural
/// member's name fails Resources.Load and is skipped with a trace — it
/// depends on the structure's deterministic placement), the surplus/off-
/// position entities destroy. The alignment judgment is pure
/// (TrapLayoutAlign — the same 3-unit radius the position-key replay uses).
/// A snapshot arriving before the local world is ready defers to the pump. RemoteApply: the
/// materialization/destroy must never re-report.
/// </summary>
internal sealed class TrapLayoutApplication(IWorldControl world, ItemKernelAuthority kernel, ILogger<TrapLayoutApplication> log)
{
	private readonly IWorldControl _world = world;
	private readonly ILogger<TrapLayoutApplication> _log = log;

	private (WorldReportGeneration Generation, IReadOnlyList<TrapLayoutEntryMsg> Entries)? _pending;

	internal void BindToSession() => _world.TrapLayoutReceived += OnTrapLayoutReceived;

	internal void Unbind()
	{
		_world.TrapLayoutReceived -= OnTrapLayoutReceived;
		Reset();
	}

	internal void Reset() => _pending = null;

	/// <summary>Pump: apply a deferred snapshot once generation finished.</summary>
	internal void Update(bool enteringWorld)
	{
		if (_pending is not { } pending || enteringWorld || !HarmonyTraverse.HasLiveWorld)
		{
			return;
		}

		Reset();
		if (WorldReportGeneration.Relate(pending.Generation, _world.CurrentGeneration) == WorldGenerationRelation.Current)
		{
			Apply(pending.Entries);
		}
	}

	private void OnTrapLayoutReceived(IReadOnlyList<TrapLayoutEntryMsg> entries)
	{
		if (_world.CurrentGeneration is { } stamp)
		{
			_pending = (new(stamp.RunEpoch, stamp.LayerIndex), entries);
		}
	}

	private void Apply(IReadOnlyList<TrapLayoutEntryMsg> hostLayout)
	{
		var local = TrapEntityScan.Scan();
		var localEntries = new List<TrapLayoutEntryMsg>(local.Count);
		foreach (var entity in local)
		{
			localEntries.Add(entity.Entry);
		}

		var alignment = TrapLayoutAlign.Align(hostLayout, localEntries);
		_log.LogInformation("[TrapLayout] aligning: {Spawn} to materialize, {Destroy} to destroy.", alignment.ToSpawn.Count, alignment.ToDestroy.Count);

		// One entity can produce SEVERAL layout entries (a turret is both the
		// TurretFired and the TurretSelfDestructed position; a mine is both
		// MinePressed and MineExploded), so the same prefab at the same position
		// can appear more than once in ToSpawn. Materializing per entry would
		// instantiate a duplicate copy — and, since the entries now carry the
		// SAME creation key, two copies would share one identity. The pure
		// judgment collapses them (the keyed entry wins).
		var materialization = TrapLayoutMaterialization.Deduplicate(alignment.ToSpawn);
		if (materialization.CollapsedCount > 0)
		{
			_log.LogInformation("[TrapLayout] collapsed {Count} duplicate layout entry(ies) describing the same entity.", materialization.CollapsedCount);
		}

		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			if (alignment.ToSpawn.Any(e => EntityEventProfiles.IsCrystal(e.Kind))
				|| alignment.ToDestroy.Any(i => local[i].Component is CrystalBehaviour))
			{
				CrystalLayoutRepair.Apply(hostLayout, local, alignment, kernel.QueryWorldEntities(), _log);
			}

			foreach (var index in alignment.ToDestroy)
			{
				var entity = local[index].Component;
				if (entity is CrystalBehaviour)
				{
					continue;
				}
				if (entity is GeyserScript geyser)
				{
					GeyserStateTable.MarkRemoved(geyser);
				}

				_log.LogInformation("[TrapLayout] destroying surplus {Kind} at ({X:F1},{Y:F1}).",
					localEntries[index].Kind, entity.transform.position.x, entity.transform.position.y);
				Object.Destroy(TrapEntityScan.ReplayObjectOf(entity));
			}

			foreach (var entry in materialization.Entries)
			{
				if (!EntityEventProfiles.IsCrystal(entry.Kind))
				{
					Materialize(entry);
				}
			}
		}
	}

	private void Materialize(TrapLayoutEntryMsg entry)
	{
		var placed = EntityEventProfiles.IsPlacedHazard(entry.Kind);
		var facts = placed ? kernel.QueryWorldEntities() : null;
		var spent = TrapStateProfiles.SpentAt(facts, entry.Kind, entry.X, entry.Y);
		if (spent == EntityEventKind.CaveTicksSpawned
			|| (placed && entry.Kind != EntityEventKind.CaveTicksSpawned && TrapStateProfiles.BearTrapDestroyed(facts, entry.X, entry.Y)))
		{
			return;
		}

		var isGeyser = entry.Kind == EntityEventKind.GeyserActivated;
		// Older layout snapshots used the native stock geyser's child name.
		var prefabName = isGeyser && entry.PrefabName == "imbouttablow" ? "geyser" : entry.PrefabName;
		var prefab = Resources.Load<GameObject>(prefabName);
		if (placed && prefab != null && (entry.Kind == EntityEventKind.CaveTicksSpawned
			? !prefab.TryGetComponent<CaveTickSpawner>(out _)
			: !prefab.TryGetComponent<BearTrap>(out _)))
		{
			_log.LogWarning("[TrapLayout] unexpected prefab for {Kind} at ({X},{Y}).", entry.Kind, entry.X, entry.Y);
			return;
		}
		if (prefab == null) // Unity object — == (a structural member's name is not a loadable prefab)
		{
			if (placed)
			{
				_log.LogWarning("[TrapLayout] cannot restore {Kind} at ({X},{Y}) from {Prefab}.", entry.Kind, entry.X, entry.Y, prefabName);
				return;
			}

			_log.LogInformation("[TrapLayout] {Kind} at ({X:F1},{Y:F1}) has no loadable prefab '{Prefab}' — skipped (structural member, the structure's placement is deterministic).",
				entry.Kind, entry.X, entry.Y, entry.PrefabName);
			return;
		}

		var position = new Vector3(entry.X, entry.Y, 0f);
		var rotation = Quaternion.identity;
		var isMountedBuilding = entry.Kind is EntityEventKind.FanBladesChanged or EntityEventKind.LaserDroneMounted or EntityEventKind.DrillPodRepaired;
		if (isMountedBuilding)
		{
			rotation = prefab.transform.rotation;
		}
		else if (isGeyser)
		{
			var spout = prefab.GetComponentInChildren<GeyserScript>(true);
			if (spout == null) // Unity object — ==
			{
				_log.LogWarning("[TrapLayout] geyser prefab '{Prefab}' has no spout.", prefabName);
				return;
			}
			position -= spout.transform.position - prefab.transform.position;
			rotation = prefab.transform.rotation;
		}

		var go = Object.Instantiate(prefab, position, rotation);
		// The copy's Start runs AFTER this method returned, so the enclosing
		// RemoteApply scope is already gone by then — without this marker the
		// materialization would report itself as a RUNTIME creation, and the host
		// would materialize a second copy of a trap it already owns (the layout
		// is host-authoritative: a replay must never re-report).
		go.AddComponent<SpawnReplayMarker>();
		if (placed && go.TryGetComponent<BearTrap>(out var trap))
		{
			if (entry.CreationKey is null && go.TryGetComponent<BuildingEntity>(out var mount) && WorldGeneration.world != null)
			{
				var world = WorldGeneration.world;
				NativeBuildingSeat.Bind(world, mount, GeneratedBuildingMount.BearTrapSeat(world, position));
			}
			if (spent == EntityEventKind.BearTrapReleased)
			{
				TrapStateActions.ApplyBearTrapReleased(trap, live: false);
			}
			else if (spent == EntityEventKind.BearTrapClamped)
			{
				TrapStateActions.ApplyBearTrapClamped(trap, live: false);
			}
		}
		if (isGeyser && entry.CreationKey is null && go.TryGetComponent<BuildingEntity>(out var geyserBuilding))
		{
			BindGeneratedGeyserSeat(geyserBuilding);
		}
		if (isMountedBuilding && go.TryGetComponent<BuildingEntity>(out var building) && WorldGeneration.world != null)
		{
			GeneratedBuildingMount.BindSupport(WorldGeneration.world, building);
		}

		if (entry.CreationKey is { } creationKey)
		{
			// The host scanned this entry off its OWN copy, which carries the
			// runtime-creation marker: stamping the same identity here makes the
			// runtime-entity snapshot's record for this trap bind THIS copy by
			// key (the positional 1 m fallback is gone), and the death hook
			// reports the same key.
			var entity = go.GetComponent<BuildingEntity>();
			if (entity != null) // Unity object — ==
			{
				RuntimeEntityCreation.Stamp(entity, RuntimeEntityKey.FromKeyMsg(creationKey));
			}
			else
			{
				_log.LogWarning("[TrapLayout] materialized {Kind} at ({X:F1},{Y:F1}) from '{Prefab}' carries a creation key but has no BuildingEntity — the identity cannot be stamped.",
					entry.Kind, entry.X, entry.Y, entry.PrefabName);
			}
		}

		_log.LogInformation("[TrapLayout] materialized {Kind} at ({X:F1},{Y:F1}) from '{Prefab}'.",
			entry.Kind, entry.X, entry.Y, entry.PrefabName);
	}

	private static void BindGeneratedGeyserSeat(BuildingEntity building)
	{
		var world = WorldGeneration.world;
		if (world == null) // Unity object — ==
		{
			return;
		}

		// DistributeEntities places the geyser 0.6 above the hit and chooses support 0.5 below it.
		var seat = world.WorldToBlockPos((Vector2)building.transform.position + Vector2.down * 1.1f);
		NativeBuildingSeat.Bind(world, building, seat);
	}
}
