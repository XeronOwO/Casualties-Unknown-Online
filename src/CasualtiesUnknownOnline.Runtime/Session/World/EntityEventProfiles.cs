using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The runtime owns kind-specific address and replay rules; the kernel stores opaque kinds.
/// </summary>
internal static class EntityEventProfiles
{
	/// <summary>One-shot consumptions land in the late-joiner snapshot; repeatable events do not (each side's copy re-arms naturally, the vanilla behaviour).</summary>
	private static readonly HashSet<EntityEventKind> OneShotConsumptions =
	[
		EntityEventKind.MineExploded,
		EntityEventKind.SpikeStabbed,
		EntityEventKind.StalactiteDropped,
		EntityEventKind.SoundCannonFired,
		EntityEventKind.TurretSelfDestructed,
		EntityEventKind.CrystalFragileBroken,
		EntityEventKind.CaveTicksSpawned,
		EntityEventKind.ShuttleDoorOpened,
		EntityEventKind.LifepodShowerActivated,
		EntityEventKind.BioTerminalUnlocked,
		EntityEventKind.MedStationHealed,
		EntityEventKind.BatteryInserted,
		EntityEventKind.CrystalUnstableExploded,
		EntityEventKind.CrystalMetamorphicTriggered,
		EntityEventKind.CrystalShySwapped,
		EntityEventKind.CrystalHealingUsed,
		EntityEventKind.CrystalEMPActivated,
		EntityEventKind.CrystalMimicTriggered,
		EntityEventKind.GroundGlassConsumed,
	];

	/// <summary>
	/// Repeatable TRAP-STATE events that are transient presentation only: the
	/// entity's native cooldown/reload re-arms it, so the kernel must not keep
	/// a permanent Triggered fact and replay it on every periodic checkpoint.
	/// Durable repeatable state (bear-trap clamp, lifepod heat) is NOT here.
	/// </summary>
	private static readonly HashSet<EntityEventKind> TransientTrapStates =
	[
		EntityEventKind.GeyserActivated,
		EntityEventKind.TurretFired,
		EntityEventKind.GunMineFired,
		EntityEventKind.KeypadPressed,
		EntityEventKind.SoundCannonCharging,
	];

	internal static bool IsOneShotConsumption(EntityEventKind kind) => OneShotConsumptions.Contains(kind);

	internal static bool IsFirstContact(EntityEventKind kind) => kind is EntityEventKind.CrystalHealingUsed
		or EntityEventKind.CrystalShySwapped or EntityEventKind.MedStationHealed;

	internal static bool ValidFirstContact(EntityEventMsg msg) => IsFirstContact(msg.Kind) && msg.ExactPlacement
		&& msg.Generation is not null && msg.Position is { } mount && float.IsFinite(mount.X) && float.IsFinite(mount.Y)
		&& msg.CreationKey is null && msg.Extra == 0 && msg.Drops.Count == 0 && msg.BlastPoint is null && msg.Exchange is null;

	internal static bool ValidLaunch(EntityEventMsg msg, bool host)
	{
		if (msg.Kind == EntityEventKind.KeypadPressed)
		{
			return msg.Extra <= 9 && msg.Drops.Count == 0 && msg.BlastPoint is null && msg.Exchange is null;
		}

		if (msg.BlastPoint is { } point)
		{
			if (msg.Kind != EntityEventKind.CrystalUnstableExploded || msg.Position is not { } mount)
			{
				return false;
			}
			// The native five-second countdown jitters the final point by timer * 0.07.
			var dx = point.X - mount.X;
			var dy = point.Y - mount.Y;
			return dx * dx + dy * dy <= 0.5f * 0.5f;
		}
		return msg.Kind != EntityEventKind.JumpPadLaunched
			|| (msg.Drops.Count == 0 && (msg.Extra == 0 || (host && msg.Extra == 1)));
	}

	internal static bool IsCrystal(EntityEventKind kind) => kind is EntityEventKind.CrystalFragileBroken
		or EntityEventKind.CrystalUnstableTicked or EntityEventKind.CrystalUnstableExploded or EntityEventKind.CrystalElectricShocked
		or EntityEventKind.CrystalMetamorphicTriggered or EntityEventKind.CrystalMimicTriggered or EntityEventKind.CrystalShySwapped
		or EntityEventKind.CrystalEMPActivated or EntityEventKind.CrystalTeleportTriggered
		or EntityEventKind.CrystalHealingUsed or EntityEventKind.CrystalKineticLaunched;

	// Generated crystals can overlap inside one cell. A later checkpoint must still address the original crystal.
	internal static bool IsPlacedHazard(EntityEventKind kind) =>
		kind is EntityEventKind.BearTrapClamped or EntityEventKind.BearTrapReleased or EntityEventKind.CaveTicksSpawned;

	internal static EntityPosition TriggerPosition(EntityEventKind kind, float x, float y) =>
		IsCrystal(kind) || IsFirstContact(kind) || IsPlacedHazard(kind) ? EntityPosition.FromPlacement(x, y) : EntityPosition.FromWorld(x, y);

	/// <summary>True for repeatable trap-state events that must not be snapshotted/projected as durable state.</summary>
	internal static bool IsTransientTrapState(EntityEventKind kind) => TransientTrapStates.Contains(kind);

	internal static bool ValidConsumption(TrapConsumptionFact fact) => fact.Kind is > 0 and <= byte.MaxValue
		&& IsOneShotConsumption((EntityEventKind)fact.Kind)
		&& (fact.Exchange is null || (fact.Kind == (int)EntityEventKind.CrystalShySwapped && fact.Exchange.IsValid()))
		&& ((EntityEventKind)fact.Kind switch
		{
			EntityEventKind.BatteryInserted => fact.Position.Placement is not null && fact.Position.IsExact() && fact.Extra <= 1,
			var kind when IsFirstContact(kind) => fact.Position.Placement is not null && fact.Position.IsExact() && fact.Extra == 0,
			var kind when IsCrystal(kind) => fact.Position.Placement is not null && fact.Position.IsExact(),
			EntityEventKind.GroundGlassConsumed => fact.Position.PrefabId == "glassshards" && fact.Position.IsExact() && fact.Extra == 0,
			_ => true,
		});

	internal static EntityPosition? ReadExactAddress(EntityEventMsg row) => row.Position is { } position
		? ReadExactAddress(row.Kind, position.X, position.Y, row.ExactPlacement, row.CreationKey) : null;

	internal static EntityPosition? ReadExactAddress(EntityEventKind kind, float x, float y, bool exactPlacement, RuntimeEntityKeyMsg? key)
	{
		if (!float.IsFinite(x) || !float.IsFinite(y))
		{
			return null;
		}

		if (key is null)
		{
			return exactPlacement ? EntityPosition.FromPlacement(x, y) : null;
		}

		var address = EntityPosition.FromWorld(x, y) with
		{
			PrefabId = key.Id,
			CreatorId = key.CreatorSteamId,
			CreationSequence = key.CreationSequence,
		};
		return !exactPlacement && address.IsExact() && address.X == key.CellX && address.Y == key.CellY
			&& (kind != EntityEventKind.FanBladesChanged || key.Id == "fan") ? address : null;
	}

	internal static bool ValidState(TrapStateFact fact) => fact.Kind switch
	{
		(int)EntityEventKind.BatteryInserted => false, // The socket and first-gift consumption own all durable state.
		(int)EntityEventKind.ScrapEaterProgress => fact.Position.IsExact() && fact.Extra == 0
			&& fact.PaidAmount > 0f && float.IsFinite(fact.PaidAmount) && fact.Phase is TrapPhase.Triggered or TrapPhase.Disabled,
		(int)EntityEventKind.FanBladesChanged => fact.Position.IsExact() && fact.Position.PrefabId is null or "fan"
			&& fact.Extra is >= 1 and <= 3 && fact.PaidAmount == 0f && fact.Phase == TrapPhase.Triggered,
		_ => fact.PaidAmount == 0f,
	};
}
