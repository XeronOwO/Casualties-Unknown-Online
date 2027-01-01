using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Pure mapping from the entity-event channel's <see cref="EntityEventKind"/>
/// to the kernel trap-state phase. Events that are only transient presentation
/// (fence hit, cactus bump, jump-pad flash, ...) return null and do not move
/// the kernel state machine.
/// </summary>
internal static class TrapStateProfiles
{
	internal static EntityEventKind? SpentAt(WorldEntityState? state, EntityEventKind kind, float x, float y)
	{
		if (state is null)
		{
			return null;
		}

		var mount = EntityPosition.FromPlacement(x, y);
		if (kind == EntityEventKind.CaveTicksSpawned || EntityEventProfiles.IsCrystal(kind))
		{
			return state.HasConsumption(mount, (int)kind) ? kind : null;
		}

		if (!EntityEventProfiles.IsPlacedHazard(kind))
		{
			return null;
		}

		if (state.TrapStates.Any(s => s.Position == mount && s.Kind == (int)EntityEventKind.BearTrapReleased))
		{
			return EntityEventKind.BearTrapReleased;
		}

		return state.TrapStates.Any(s => s.Position == mount && s.Kind == (int)EntityEventKind.BearTrapClamped)
			? EntityEventKind.BearTrapClamped : null;
	}

	internal static bool CrystalDestroyed(WorldEntityState? state, float x, float y, string prefabId) =>
		state is not null && (state.BuildingHealth.Any(h => h.Position.Placement == (x, y)
			&& h.Position.PrefabId == prefabId && h.Health < 0.5f)
			|| state.Consumptions.Any(c => c.Position == EntityPosition.FromPlacement(x, y)
				&& (EntityEventKind)c.Kind is EntityEventKind.CrystalFragileBroken or EntityEventKind.CrystalUnstableExploded
					or EntityEventKind.CrystalMetamorphicTriggered));

	internal static bool BearTrapDestroyed(WorldEntityState? state, float x, float y) =>
		state?.BuildingHealth.Any(h => h.Health <= 0f && h.Position.PrefabId == "beartrap"
			&& h.Position.Placement == (x, y)) == true;

	internal static TrapPhase? Map(EntityEventKind kind) => kind switch
	{
		// Pre-trigger warning edges.
		EntityEventKind.MinePressed => TrapPhase.Warning,
		EntityEventKind.CrystalUnstableTicked => TrapPhase.Warning,

		// Trigger/consumption edges. TurretFired and GeyserActivated are
		// deliberately NOT here: they are repeatable cooldown-driven
		// presentation (the native turret reload / geyser cooldown re-arms the
		// entity), so there is no durable kernel state to restore. Recording
		// them as a permanent Triggered fact made the 60 s checkpoint resend
		// replay the old shot/eruption on every cycle.
		EntityEventKind.MineExploded => TrapPhase.Triggered,
		EntityEventKind.SpikeStabbed => TrapPhase.Triggered,
		EntityEventKind.BearTrapClamped => TrapPhase.Triggered,
		EntityEventKind.StalactiteDropped => TrapPhase.Triggered,
		EntityEventKind.SoundCannonFired => TrapPhase.Triggered,
		EntityEventKind.CrystalFragileBroken => TrapPhase.Triggered,
		EntityEventKind.CaveTicksSpawned => TrapPhase.Triggered,
		EntityEventKind.ShuttleDoorOpened => TrapPhase.Triggered,
		EntityEventKind.LifepodHeatChanged => TrapPhase.Triggered,
		EntityEventKind.LifepodShowerActivated => TrapPhase.Triggered,
		EntityEventKind.BioTerminalUnlocked => TrapPhase.Triggered,
		EntityEventKind.CrystalMetamorphicTriggered => TrapPhase.Triggered,
		EntityEventKind.CrystalEMPActivated => TrapPhase.Triggered,
		EntityEventKind.CrystalMimicTriggered => TrapPhase.Triggered,
		EntityEventKind.FanBladesChanged => TrapPhase.Triggered,

		// Destroyed/terminal edges.
		EntityEventKind.TurretSelfDestructed => TrapPhase.Disabled,
		EntityEventKind.CrystalUnstableExploded => TrapPhase.Disabled,

		// The native trap releases the limb but has already spent its trigger.
		EntityEventKind.BearTrapReleased => TrapPhase.Disabled,

		_ => null,
	};
}
