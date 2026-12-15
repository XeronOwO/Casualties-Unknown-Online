using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Shared crystal-family state actions (extracted from TrapStateActions at the
/// 600-line gate when the unstable-crystal ticking joined the family) — the
/// SAME application runs on the host (TrapEffectApplier) and on the replaying
/// guests (TrapVisualReplay): find the crystal at the event position, apply the
/// transition, the crystal's own Update/animation drives the rest. Each action
/// mirrors the game's own code path (the trigger side ran the original) and
/// returns <see cref="TrapActionOutcome"/>: APPLIED when it wrote the
/// transition, ALREADY IN STATE when the local copy had consumed it (a
/// duplicate event — the two-trigger race: both sides touched the same crystal
/// almost simultaneously), and NOT APPLICABLE when this copy cannot carry the
/// fact at all (the divergence case — a restore must not count such a row as
/// reached; see <see cref="TrapActionVerdict"/>).
/// </summary>
internal static class CrystalStateActions
{
	/// <summary>The internal effect types whose one-shot latch this library mirrors —
	/// found by runtime type name through <see cref="CrystalEffectAccess"/>, the same way
	/// the mimic and the unstable accessors find theirs.</summary>
	private const string EmpTypeName = "CrystalEMP";

	private const string MetamorphicTypeName = "CrystalMetamorphic";

	internal static CrystalBehaviour? Find(Vector2 position, string? effect = null)
	{
		foreach (var crystal in Object.FindObjectsByType<CrystalBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (crystal.build == null || crystal.build.health < 0.5f)
			{
				continue;
			}
			var point = GeneratedBuildingMount.PositionOf(crystal.build);
			if (point.x == position.x && point.y == position.y
				&& (effect == null || CrystalEffectAccess.Find(crystal, effect) is not null))
			{
				return crystal;
			}
		}
		return null;
	}

	/// <summary>Fragile crystal: consume the break — glass sound + health = 0 as a
	/// REMOTE death (the drops rolled on the triggering side). The position key
	/// already located the crystal (CrystalEffect is a plain class, not a
	/// component — the CrystalBehaviour carries the transform); the health
	/// check drops duplicates.</summary>
	internal static TrapActionOutcome ApplyCrystalFragile(CrystalBehaviour crystal)
	{
		if (crystal.build.health < 0.5f)
		{
			return TrapActionOutcome.AlreadyInState; // already consumed — a duplicate event
		}

		if (!CallContext.IsWithin(CallContext.Origin.WorldSnapshot))
		{
			Sound.Play("glass", crystal.transform.position, false, true, null, 1f, 1f, false, false);
		}
		RemoteEntityDeath.Mark(crystal.build, replayAnimalDeath: false);
		crystal.build.health = 0f;
		return TrapActionOutcome.Applied;
	}

	/// <summary>The effect owns the cooldown for both touch and hit. Its native update rearms it.</summary>
	internal static TrapActionOutcome ApplyCrystalElectric(CrystalBehaviour crystal)
	{
		var effect = CrystalEffectAccess.Find(crystal, "CrystalElectric");
		if (effect is null)
		{
			return TrapActionOutcome.NotApplicable;
		}

		var cooldown = Traverse.Create(effect).Field("cooldown");
		if (!cooldown.FieldExists() || cooldown.GetValue() is not float remaining)
		{
			return TrapActionOutcome.NotApplicable;
		}

		if (remaining > 0f)
		{
			return TrapActionOutcome.AlreadyInState;
		}

		cooldown.SetValue(30f);
		Sound.Play("zap", crystal.transform.position, false, true, null, 1f, 1f, false, false);
		PlayerCamera.main.shaker.Shake(200f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Teleport crystal touched (CrystalTeleport.cs:14-38): the
	/// triggering side's body teleports locally — position/consciousness/shock/
	/// velocity ride the 20 Hz player entity stream. The shared observable is
	/// the exact 2D observerlaugh + FlashBrief the trigger side played; this
	/// event is repeatable (no crystal latch) and does not write any entity
	/// state.</summary>
	internal static TrapActionOutcome ApplyCrystalTeleport(CrystalBehaviour crystal)
	{
		Sound.Play("observerlaugh", Vector2.zero, true, false, null, 1f, 1f, true, true);
		PlayerCamera.main.StartCoroutine("FlashBrief");
		return TrapActionOutcome.Applied;
	}

	/// <summary>Unstable crystal ticked (transient): THIS side's copy now replays
	/// the 5 s pre-explosion ticking the trigger side's StartTimer started
	/// (CrystalUnstable.cs:31-37) — the crystaltick sound + the CrystalTickingReplay
	/// component's glowing/jittering visual driven from this side's OWN clock.
	/// The private timerStarted/timer latches are NOT written: a written latch
	/// would make the local CrystalUnstable.Update count down and explode the
	/// crystal naturally, double-applying the world effects that the
	/// CrystalUnstableExploded event already replays (the mine-press rule). A
	/// copy already ticking natively (its local player touched it — the
	/// two-trigger race) or already replaying drops.</summary>
	internal static TrapActionOutcome ApplyCrystalUnstableTicked(CrystalBehaviour crystal)
	{
		if (CrystalUnstableAccess.IsTimerStarted(crystal) || CrystalTickingReplay.IsPresent(crystal))
		{
			return TrapActionOutcome.AlreadyInState; // already ticking natively / already replaying — a duplicate event
		}

		Sound.Play("crystaltick", crystal.transform.position, true, false, crystal.transform, 1f, 1f, false, false);
		CrystalTickingReplay.Begin(crystal);
		return TrapActionOutcome.Applied;
	}

	/// <summary>Mimic crystal triggered: consume the one-shot latch (the
	/// observerlaugh + crystalenemy spawns ran on the triggering side; the
	/// spawned enemies ride EntitySpawned + EnemyRuntimeSpawn, never here).
	/// Live replays play the SAME 2D observerlaugh call as the trigger side
	/// (CrystalMimic.cs:29/43); a late-joiner snapshot replay passes
	/// playSound=false — an old laugh must not fire over the joiner. The access
	/// helper's verdict is passed through UNCHANGED: "the latch was already
	/// consumed" and "this crystal carries no mimic effect" are different answers
	/// (see the class doc), and only the second is a row the restore must count as
	/// refused.</summary>
	internal static TrapActionOutcome ApplyCrystalMimic(CrystalBehaviour crystal, bool playSound)
	{
		var outcome = CrystalMimicAccess.TryActivate(crystal);
		if (outcome is not TrapActionOutcome.Applied)
		{
			return outcome; // already consumed (a duplicate) or no mimic on this copy (not applicable)
		}

		if (playSound)
		{
			Sound.Play("observerlaugh", Vector2.zero, true, false, null, 1f, 1f, true, true);
		}

		return TrapActionOutcome.Applied;
	}

	/// <summary>Metamorphic crystal triggered: the trigger side's path is the white
	/// screen flash + health = 0 + 1..4 drops + the laugh (CrystalMetamorphic.cs:16-35),
	/// and the DROPS are the trigger side's item-domain fact. This action mirrors the
	/// ENTITY half: the effect's `activated` latch (the one-shot mark its patch reports,
	/// `TrapCrystalPatch.MetamorphicTouchedPrefix/Postfix`), the white flash, and the
	/// health kill as a REMOTE death (no drop roll here: the drops the saved/triggering
	/// world already rolled must not be rolled again).
	///
	/// The LATCH is why the death alone is not enough: `health = 0` only makes the
	/// entity's own Update destroy it on its NEXT run (BuildingEntity.cs:56) and
	/// `RemoteEntityDeath` suppresses only the BUILDING's drop roll, not this effect's
	/// own — so in the frame between the replay and that Update the peer's own player
	/// could still touch the crystal, run the game's own `Touched`, and roll a second set
	/// of 1..4 drops, because the guard that method checks IS this latch
	/// (CrystalMetamorphic.cs:18-21/:27-33). The latch is therefore written FIRST, like
	/// the EMP and shy actions write theirs, which also makes the local-touch race end at
	/// the replay instead of at the next frame. A crystal already gone (health 0) is a
	/// duplicate; one carrying no metamorphic effect is NOT APPLICABLE (the effect list is
	/// rolled per crystal).
	///
	/// Unlike <see cref="ApplyCrystalFragile"/>, whose kind has no latch and rolls no
	/// drops of its own, this kind needs both marks: the latch for the effect's guard and
	/// the remote death for the building's drops.</summary>
	internal static TrapActionOutcome ApplyCrystalMetamorphic(CrystalBehaviour crystal)
	{
		if (crystal.build.health < 0.5f)
		{
			return TrapActionOutcome.AlreadyInState; // the crystal is already gone — a duplicate event
		}

		var outcome = CrystalEffectAccess.TryActivate(crystal, MetamorphicTypeName);
		if (outcome is not TrapActionOutcome.Applied)
		{
			return outcome; // already consumed (a duplicate) or no metamorphic effect on this copy (not applicable)
		}

		if (!CallContext.IsWithin(CallContext.Origin.WorldSnapshot))
		{
			PlayerCamera.main.StartCoroutine("FlashBrief");
			Sound.Play("crystalenemylaugh", crystal.transform.position, true, false, null, 1f, 1f, false, false);
		}
		RemoteEntityDeath.Mark(crystal.build, replayAnimalDeath: false);
		crystal.build.health = 0f;
		return TrapActionOutcome.Applied;
	}

	internal static TrapActionOutcome ApplyCrystalKinetic(CrystalBehaviour crystal)
	{
		var effect = CrystalEffectAccess.Find(crystal, "CrystalKinetic");
		if (effect is null)
		{
			return TrapActionOutcome.NotApplicable;
		}
		var cooldown = Traverse.Create(effect).Field("cooldown");
		if (cooldown.GetValue<float>() > 0f)
		{
			return TrapActionOutcome.AlreadyInState;
		}
		cooldown.SetValue(1f);
		Sound.Play("mushroombounce", crystal.transform.position, false, true, null, 1f, 1f, false, false);
		PlayerCamera.main.shaker.Shake(100f);
		return TrapActionOutcome.Applied;
	}

	/// <summary>EMP crystal activated: the battery drain rides the item domain (the
	/// trigger side drained ITS OWN player's batteries — CrystalEMP.cs:21-31); this
	/// action writes the state the row names — the effect's `activated` latch — and the
	/// observables: the white flash + the crystalemp sound + the shake
	/// (CrystalEMP.cs:32-34).
	///
	/// The LATCH is not optional: the crystal's own Update returns unless it is set
	/// (CrystalEMP.cs:54-58) and only then lerps the sprite to black, so a replay that
	/// skipped it left the crystal permanently WHITE, and — worse — still armed, so this
	/// side's own player could touch it and drain their own batteries. The latch is
	/// mirrored through <see cref="CrystalEffectAccess"/> with the same tri-state the
	/// mimic uses: a duplicate answers ALREADY IN STATE and a crystal carrying no EMP
	/// effect is NOT APPLICABLE (the effect list is rolled per crystal).</summary>
	internal static TrapActionOutcome ApplyCrystalEMP(CrystalBehaviour crystal)
	{
		var outcome = CrystalEffectAccess.TryActivate(crystal, EmpTypeName);
		if (outcome is not TrapActionOutcome.Applied)
		{
			return outcome; // already consumed (a duplicate) or no EMP on this copy (not applicable)
		}

		if (CallContext.IsWithin(CallContext.Origin.WorldSnapshot))
		{
			crystal.SetColor(Color.black);
		}
		else
		{
			crystal.SetColor(Color.white);
			Sound.Play("crystalemp", crystal.transform.position, true, false, null, 1f, 1f, false, false);
			PlayerCamera.main.shaker.Shake(200f);
		}
		return TrapActionOutcome.Applied;
	}
}
