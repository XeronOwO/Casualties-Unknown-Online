using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// The sync-domain trap entity scan — the SHARED component table for the
/// host's layout scanner and the guest's local layout enumeration: one row
/// per component type. The crystal family uses the CrystalBehaviour base.
/// Each instance may produce several layout entries (a turret
/// is both the TurretFired and the TurretSelfDestructed position). The prefab name is the
/// instance's own scene name with the "(Clone)" suffix stripped — the host's
/// scene IS the fact, never a hand-built kind→prefab table; a structural
/// member (its name carries no Clone suffix, e.g. the shuttle door inside the
/// drill pod) fails the guest's Resources.Load and is skipped with a trace —
/// structural members depend on the structure's deterministic placement.
/// </summary>
internal static class TrapEntityScan
{
	private readonly struct Row
	{
		internal Type Component { get; init; }

		internal Func<Component, EntityEventKind[]> Kinds { get; init; }
	}

	private static readonly Row[] Rows =
	[
		new Row { Component = typeof(MineScript), Kinds = _ => [EntityEventKind.MinePressed, EntityEventKind.MineExploded] },
		new Row { Component = typeof(SpikeStabberScript), Kinds = _ => [EntityEventKind.SpikeStabbed] },
		new Row { Component = typeof(BearTrap), Kinds = _ => [EntityEventKind.BearTrapClamped, EntityEventKind.BearTrapReleased] },
		new Row { Component = typeof(BarbedFence), Kinds = _ => [EntityEventKind.BarbedFenceHit] },
		new Row { Component = typeof(CoilScript), Kinds = _ => [EntityEventKind.CoilShocked] },
		new Row { Component = typeof(CactusScript), Kinds = _ => [EntityEventKind.CactusHit] },
		new Row { Component = typeof(JumpPadScript), Kinds = _ => [EntityEventKind.JumpPadLaunched] },
		new Row { Component = typeof(StalactiteDropper), Kinds = _ => [EntityEventKind.StalactiteDropped] },
		new Row { Component = typeof(GeyserScript), Kinds = _ => [EntityEventKind.GeyserActivated] },
		new Row { Component = typeof(SoundCannon), Kinds = _ => [EntityEventKind.SoundCannonFired] },
		new Row { Component = typeof(FanTrap), Kinds = _ => [EntityEventKind.FanBladesChanged] },
		new Row { Component = typeof(LaserDroneScript), Kinds = _ => [EntityEventKind.LaserDroneMounted] },
		new Row { Component = typeof(DrillPod), Kinds = _ => [EntityEventKind.DrillPodRepaired] },
		new Row { Component = typeof(GunmineScript), Kinds = _ => [EntityEventKind.GunMineFired] },
		new Row { Component = typeof(TurretScript), Kinds = _ => [EntityEventKind.TurretFired, EntityEventKind.TurretSelfDestructed] },
		new Row { Component = typeof(CrystalBehaviour), Kinds = CrystalKinds },
		new Row { Component = typeof(CaveTickSpawner), Kinds = _ => [EntityEventKind.CaveTicksSpawned] },
		new Row { Component = typeof(BananaPlantSlip), Kinds = _ => [EntityEventKind.BananaPlantSlip] },
		new Row { Component = typeof(GrabberPlant), Kinds = _ => [EntityEventKind.GrabberGrabbed] },
		new Row { Component = typeof(ShuttleStartOpen), Kinds = _ => [EntityEventKind.ShuttleDoorOpened] },
		new Row { Component = typeof(LifepodController), Kinds = _ => [EntityEventKind.LifepodHeatChanged, EntityEventKind.LifepodShowerActivated] },
		new Row { Component = typeof(BioTerminalScript), Kinds = _ => [EntityEventKind.BioTerminalUnlocked] },
		new Row { Component = typeof(ScrapEaterScript), Kinds = _ => [EntityEventKind.ScrapEaterProgress] },
		new Row { Component = typeof(MedStationScript), Kinds = _ => [EntityEventKind.MedStationHealed] },
		new Row { Component = typeof(BatteryRecharger), Kinds = _ => [EntityEventKind.BatteryInserted] },
	];

	/// <summary>One scanned local entity: the layout entry plus the live component (the application resolves it for destroys).</summary>
	internal readonly struct Scanned
	{
		internal TrapLayoutEntryMsg Entry { get; init; }

		internal Component Component { get; init; }
	}

	/// <summary>Enumerate every sync-domain trap entity in the scene.</summary>
	internal static List<Scanned> Scan()
	{
		var groups = GroupByComponent();
		var result = new List<Scanned>();
		foreach (var row in Rows)
		{
			// The geyser type table also includes inactive chunks. Layout authority
			// must see the same set or it can remove a guest's valid saved geyser.
			var includeInactive = row.Component == typeof(GeyserScript) || row.Component == typeof(FanTrap)
				|| row.Component == typeof(LaserDroneScript) || row.Component == typeof(DrillPod) || row.Component == typeof(ScrapEaterScript)
				|| row.Component == typeof(BatteryRecharger) || row.Component == typeof(SpikeStabberScript) || row.Component == typeof(MineScript)
				|| row.Component == typeof(CrystalBehaviour) || row.Component == typeof(MedStationScript)
				|| row.Component == typeof(BearTrap) || row.Component == typeof(CaveTickSpawner);
			foreach (var component in groups[row.Component])
			{
				if (component == null || (!includeInactive && !component.gameObject.activeInHierarchy)
					|| component is GeyserScript geyser && GeyserStateTable.WasRemoved(geyser)) // Unity object — ==
				{
					continue;
				}

				var position = (Vector2)component.transform.position;
				var creationKey = RuntimeEntityCreation.TryReadOnEntityOf(component, out var key) ? key.ToKeyMsg() : null;
				if (component is CrystalBehaviour or MedStationScript or StalactiteDropper)
				{
					if (!component.TryGetComponent<BuildingEntity>(out var mount)
						|| (component is CrystalBehaviour && mount.health < 0.5f))
					{
						continue;
					}
					position = GeneratedBuildingMount.PositionOf(mount);
				}
				else if (component is FanTrap or LaserDroneScript or DrillPod or ScrapEaterScript)
				{
					// The runtime creation stream owns created copies of these stock mounts.
					if (creationKey is not null || !component.TryGetComponent<BuildingEntity>(out var building))
					{
						continue;
					}

					position = GeneratedBuildingMount.PositionOf(building);
				}

				foreach (var kind in row.Kinds(component))
				{
					result.Add(new Scanned
					{
						Entry = new TrapLayoutEntryMsg
						{
							Kind = kind,
							X = position.x,
							Y = position.y,
							PrefabName = PrefabNameOf(ReplayObjectOf(component)),
							// A runtime-created trap/mechanism carries the
							// creation marker (EntitySpawnSync stamps every
							// runtime creation); carrying its key lets the
							// guest's materialized copy hold the SAME identity
							// as the live copy, so the runtime-entity snapshot
							// binds by key instead of proximity. The marker sits
							// on the entity's GameObject while some trap scripts
							// (GeyserScript) hang on a CHILD object, so the lookup
							// walks up the transform chain.
							CreationKey = creationKey,
						},
						Component = component,
					});
				}
			}
		}

		return result;
	}

	// A periodic layout refresh used to search the whole scene once per row.
	// A single instance-ordered pass keeps the original order within each row.
	// No scene references survive the scan, including when the layer changes.
	private static Dictionary<Type, List<Component>> GroupByComponent()
	{
		var groups = new Dictionary<Type, List<Component>>(Rows.Length);
		foreach (var row in Rows)
		{
			groups.Add(row.Component, []);
		}

		foreach (var candidate in Object.FindObjectsByType(typeof(MonoBehaviour), FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
		{
			if (candidate is not MonoBehaviour component)
			{
				continue;
			}

			// Match derived scripts just as a typed Unity lookup would.
			for (var type = component.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
			{
				if (groups.TryGetValue(type, out var instances))
				{
					instances.Add(component);
				}
			}
		}

		return groups;
	}

	// The spout is the event anchor. Its parent is the BuildingEntity that the game places and removes.
	internal static GameObject ReplayObjectOf(Component component)
	{
		if (component is GeyserScript && component.transform.parent != null
			&& component.transform.parent.TryGetComponent<BuildingEntity>(out var building))
		{
			return building.gameObject;
		}
		return component.gameObject;
	}

	/// <summary>The instance's prefab name: the scene name minus the instantiation
	/// suffix. A structural member (no suffix) keeps its scene name — the guest's
	/// Resources.Load fails on it and the materialization skips it.</summary>
	internal static string PrefabNameOf(GameObject instance)
	{
		var name = instance.name;
		const string cloneSuffix = "(Clone)";
		return name.EndsWith(cloneSuffix, StringComparison.Ordinal)
			? name.Substring(0, name.Length - cloneSuffix.Length)
			: name;
	}

	/// <summary>
	/// The crystal family: the kinds live on the behaviour's private `effects` list (plain-class `CrystalFragile`,
	/// `CrystalUnstable`, …), never on the component's type name — a `CrystalBehaviour` component's type name is
	/// always `CrystalBehaviour`, which is why the old switch yielded nothing for every crystal. Each effect the
	/// crystal rolled contributes its kinds, de-duplicated: a crystal can carry several effects and the alignment
	/// must not materialize a kind twice. Non-event effects (`CrystalDripping`) contribute nothing.
	///
	/// Each row shares the mount captured before any crystal effect moved it.
	/// </summary>
	private static EntityEventKind[] CrystalKinds(Component component)
	{
		if (component is not CrystalBehaviour crystal)
		{
			return [];
		}

		var kinds = new List<EntityEventKind>();
		foreach (var effect in CrystalEffectAccess.EffectTypeNames(crystal))
		{
			foreach (var kind in KindsOfEffect(effect))
			{
				if (!kinds.Contains(kind))
				{
					kinds.Add(kind);
				}
			}
		}

		return [.. kinds];
	}

	// Both directions use the same native names. Two unstable events share one effect.
	private static readonly Dictionary<string, EntityEventKind[]> CrystalEvents = new()
	{
		["CrystalFragile"] = [EntityEventKind.CrystalFragileBroken],
		["CrystalElectric"] = [EntityEventKind.CrystalElectricShocked],
		["CrystalUnstable"] = [EntityEventKind.CrystalUnstableTicked, EntityEventKind.CrystalUnstableExploded],
		["CrystalMetamorphic"] = [EntityEventKind.CrystalMetamorphicTriggered],
		["CrystalMimic"] = [EntityEventKind.CrystalMimicTriggered],
		["CrystalShy"] = [EntityEventKind.CrystalShySwapped],
		["CrystalHealing"] = [EntityEventKind.CrystalHealingUsed],
		["CrystalKinetic"] = [EntityEventKind.CrystalKineticLaunched],
		["CrystalEMP"] = [EntityEventKind.CrystalEMPActivated],
		["CrystalTeleport"] = [EntityEventKind.CrystalTeleportTriggered],
	};

	internal static EntityEventKind[] KindsOfEffect(string name) =>
		CrystalEvents.TryGetValue(name, out var kinds) ? kinds : [];

	internal static string? EffectOf(EntityEventKind kind)
	{
		foreach (var pair in CrystalEvents)
		{
			if (Array.IndexOf(pair.Value, kind) >= 0)
			{
				return pair.Key;
			}
		}
		return null;
	}
}
