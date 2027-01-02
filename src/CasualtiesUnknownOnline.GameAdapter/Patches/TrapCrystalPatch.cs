using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Fragile crystal → CrystalFragileBroken (one-shot): an item or body touched
/// it and its health dropped to 0 (CrystalFragile.cs:14-21 — the crystal
/// shatters; the drops roll on the triggering side). CrystalFragile is
/// INTERNAL to the game assembly (unreferencable at compile time) and its
/// Touched OVERRIDES the public base (a base-class patch cannot intercept the
/// CLR dispatch), so this patch is installed DYNAMICALLY by the adapter
/// (GameAdapter.InstallDynamicPatches) on the reflected type. The postfix
/// reads the health transition — the only Touched path that writes health = 0
/// for the fragile variant is its break.
/// </summary>
internal static class TrapCrystalPatch
{
	[HarmonyPatch(typeof(CrystalBehaviour), nameof(CrystalBehaviour.SetUpEffects))]
	internal static class MountPatch
	{
		private static void Prefix(CrystalBehaviour __instance) => GeneratedBuildingMount.BindCrystal(__instance);
	}

	/// <summary>Electric crystal Shock postfix — installed dynamically with
	/// Postfix (CrystalElectric is internal too). The zap + shake replay the
	/// visible state; the electric damage hits the triggering side's body.</summary>
	internal static void ElectricShockPostfix(object __instance)
	{
		if (__instance is not CrystalEffect crystal)
		{
			return;
		}

		Report(crystal.crystal, EntityEventKind.CrystalElectricShocked);
	}

	/// <summary>Teleport crystal Touched prefix — captures the body's position
	/// BEFORE CrystalTeleport.Touched runs, so the postfix can report only a
	/// REAL teleport (the method silently returns when the 1000-iteration
	/// raycast never finds a ground point, CrystalTeleport.cs:19-37).</summary>
	internal static void TeleportTouchedPrefix(object __instance, GameObject touched, out Vector2 __state)
	{
		__state = default;
		if (__instance is not CrystalEffect crystal)
		{
			return;
		}

		if (Utils.GetBody(touched, out var body) && body != null) // Unity object — ==
		{
			__state = body.transform.position;
		}
	}

	/// <summary>Teleport crystal Touched postfix — the body moved (the crystal's
	/// random ground teleport ran): report the repeatable event. The body's new
	/// position/stats ride the 20 Hz player stream; the event replays the
	/// shared observerlaugh + FlashBrief.</summary>
	internal static void TeleportTouchedPostfix(object __instance, GameObject touched, Vector2 __state)
	{
		if (__instance is not CrystalEffect crystal)
		{
			return;
		}

		if (!Utils.GetBody(touched, out var body) || body == null) // Unity object — ==
		{
			return;
		}

		if (Vector2.Distance(__state, body.transform.position) > 1f)
		{
			Report(crystal.crystal, EntityEventKind.CrystalTeleportTriggered);
		}
	}

	internal static void FragileTouchedPrefix(object __instance, out bool __state) =>
		__state = __instance is CrystalEffect crystal && crystal.crystal.build.health >= 0.5f;

	internal static void FragileTouchedPostfix(object __instance, bool __state)
	{
		if (!__state || __instance is not CrystalEffect crystal)
		{
			return;
		}

		if (crystal.crystal.build.health >= 0.5f)
		{
			return; // not broken by this touch (the touch conditions failed)
		}

		Report(crystal.crystal, EntityEventKind.CrystalFragileBroken);
	}

	// ---- CrystalMimic (the dispatcher-level latch observation). CrystalMimic
	// is internal, but the PUBLIC dispatchers CrystalBehaviour.OnCollisionEnter2D
	// and BuildingHit are the exact entry points that invoke every effect
	// (CrystalBehaviour.cs:74-88); observing the mimic's activated false→true
	// edge there keeps this patch fully attributed (no dynamic target) while the
	// actual spawn reports ride the generic EntitySpawned channel. ----

	/// <summary>Mimic Touched — the touch flipped the activated latch (the
	/// observerlaugh + crystalenemy spawns ran; CrystalMimic.cs:23-35).</summary>
	[HarmonyPatch(typeof(CrystalBehaviour), "OnCollisionEnter2D")]
	internal static class MimicTouchedPatch
	{
		private static void Prefix(CrystalBehaviour __instance, out bool __state) =>
			__state = CrystalMimicAccess.IsActivated(__instance);

		private static void Postfix(CrystalBehaviour __instance, bool __state)
		{
			if (__state || !CrystalMimicAccess.IsActivated(__instance))
			{
				return; // not the touch that activated the mimic (or no mimic on this crystal)
			}

			Report(__instance, EntityEventKind.CrystalMimicTriggered);
		}
	}

	/// <summary>Mimic Hit — an attack flipped the activated latch (the same
	/// observerlaugh + crystalenemy spawns; CrystalMimic.cs:38-49).</summary>
	[HarmonyPatch(typeof(CrystalBehaviour), "BuildingHit")]
	internal static class MimicHitPatch
	{
		private static void Prefix(CrystalBehaviour __instance, out bool __state) =>
			__state = CrystalMimicAccess.IsActivated(__instance);

		private static void Postfix(CrystalBehaviour __instance, bool __state)
		{
			if (__state || !CrystalMimicAccess.IsActivated(__instance))
			{
				return; // not the attack that activated the mimic (or no mimic on this crystal)
			}

			Report(__instance, EntityEventKind.CrystalMimicTriggered);
		}
	}

	// ---- The phase-B crystal family (all INTERNAL classes — installed
	// dynamically by GameAdapter.InstallDynamicPatches, same rule as the two
	// above: an override cannot be intercepted through the base class). The
	// one-shot latch (timerStarted / activated) is the report trigger — the
	// prefix captures it, the postfix detects the rise. ----

	/// <summary>Unstable crystal Update — the timer crossed 5 s: the crystal
	/// exploded (CrystalUnstable.cs:40-64). The prefix captures the timer, the
	/// postfix reports the rise across the 5 s boundary — the explosion moment
	/// itself, exactly like the mine's exploded rise.</summary>
	internal static void UnstableUpdatePrefix(object __instance, out float __state) =>
		__state = Traverse.Create(__instance).Field("timer").GetValue<float>();

	internal static void UnstableUpdatePostfix(object __instance, float __state)
	{
		if (__state > 5f || Traverse.Create(__instance).Field("timer").GetValue<float>() <= 5f)
		{
			return; // not the timer crossing the 5 s explosion boundary
		}

		ReportCrystal(__instance, EntityEventKind.CrystalUnstableExploded);
	}

	/// <summary>Unstable crystal StartTimer — the false→true timerStarted edge
	/// (CrystalUnstable.cs:31-37): the touch or hit just STARTED the 5 s
	/// pre-explosion ticking (talk "..!" + crystaltick sound + the Update's
	/// glow ramp and jitter follow). The prefix captures the latch, the
	/// postfix reports the rise — the ticking's true start, exactly like the
	/// mine's pressed edge. The receiver replays ONLY the ticking visual
	/// (never the latch — a remote timerStarted would make the local
	/// CrystalUnstable.Update count down and explode the crystal naturally,
	/// double-applying the world effects the Exploded event already replays).
	/// </summary>
	internal static void UnstableTimerStartPrefix(object __instance, out bool __state) =>
		__state = Traverse.Create(__instance).Field("timerStarted").GetValue<bool>();

	internal static void UnstableTimerStartPostfix(object __instance, bool __state)
	{
		if (__state || !Traverse.Create(__instance).Field("timerStarted").GetValue<bool>())
		{
			return; // not the timerStarted false → true edge
		}

		ReportCrystal(__instance, EntityEventKind.CrystalUnstableTicked);
	}

	/// <summary>Metamorphic crystal Touched — the activated latch rose (the touch
	/// applied: FlashBrief + death + drops; CrystalMetamorphic.cs:16-35).</summary>
	internal static void MetamorphicTouchedPrefix(object __instance, out bool __state) =>
		__state = Traverse.Create(__instance).Field("activated").GetValue<bool>();

	internal static void MetamorphicTouchedPostfix(object __instance, bool __state)
	{
		if (__state || !Traverse.Create(__instance).Field("activated").GetValue<bool>())
		{
			return; // not the touch that activated it
		}

		ReportCrystal(__instance, EntityEventKind.CrystalMetamorphicTriggered);
	}

	internal static bool ShyTouchedPrefix(CrystalEffect __instance, GameObject touched) =>
		Contact(__instance, touched, EntityEventKind.CrystalShySwapped);

	internal static bool HealingTouchedPrefix(CrystalEffect __instance, GameObject touched) =>
		Contact(__instance, touched, EntityEventKind.CrystalHealingUsed);

	private static bool Contact(CrystalEffect effect, GameObject touched, EntityEventKind kind)
	{
		if (PatchBridge.Impl?.IsSessionActive != true || CallContext.IsWithin(CallContext.Origin.RemoteApply))
		{
			return true;
		}
		if (Utils.GetBody(touched, out var body) && body != null && body == PlayerCamera.main.body
			&& (kind != EntityEventKind.CrystalHealingUsed || body.alive)
			&& !Traverse.Create(effect).Field("activated").GetValue<bool>())
		{
			Report(effect.crystal, kind);
		}
		return false;
	}

	// Touched calls Burn directly. The unarmed Hit route is already accounted for by Body.Attack.
	internal static bool BurningPrefix(CrystalEffect __instance, GameObject touched, out float? __state)
	{
		__state = null;
		if (PatchBridge.Impl?.IsSessionActive != true || !Utils.GetBody(touched, out var body))
		{
			return true;
		}
		if (!CaptureScopeGuard.IsLocalPlayerBody(body) || CallContext.IsWithin(CallContext.Origin.RemoteApply))
		{
			return false;
		}

		__state = __instance.crystal.build.health;
		return true;
	}

	internal static void BurningPostfix(CrystalEffect __instance, float? __state)
	{
		if (__state is { } before && __instance.crystal.build is { } building && building != null && before > building.health)
		{
			PatchBridge.Impl?.OnBuildingEntityDamaged(building, before - building.health, playHitSound: false);
		}
	}

	internal static void KineticPrefix(float ___cooldown, out bool __state) => __state = ___cooldown <= 0f;

	internal static void KineticPostfix(CrystalEffect __instance, float ___cooldown, bool __state)
	{
		if (__state && ___cooldown > 0f)
		{
			Report(__instance.crystal, EntityEventKind.CrystalKineticLaunched);
		}
	}

	/// <summary>EMP crystal TryEMP — the activated latch rose (the EMP fired;
	/// CrystalEMP.cs:14-35).</summary>
	internal static void EmpTryEMPPrefix(object __instance, out bool __state) =>
		__state = Traverse.Create(__instance).Field("activated").GetValue<bool>();

	internal static void EmpTryEMPPostfix(object __instance, bool __state)
	{
		if (__state || !Traverse.Create(__instance).Field("activated").GetValue<bool>())
		{
			return; // not the TryEMP that activated it
		}

		ReportCrystal(__instance, EntityEventKind.CrystalEMPActivated);
	}

	private static void Report(CrystalBehaviour crystal, EntityEventKind kind) => PatchBridge.Impl?.OnTrapTriggered(
		kind, GeneratedBuildingMount.PositionOf(crystal.build), 0, crystal.transform.position);

	private static void ReportCrystal(object instance, EntityEventKind kind)
	{
		if (instance is not CrystalEffect crystal)
		{
			return;
		}

		Report(crystal.crystal, kind);
	}
}
