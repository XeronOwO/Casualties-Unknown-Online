using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Captures which nap coroutine the local body started. <c>Body.TakeANap</c>
/// chooses <c>NapCoroutine</c> or <c>AltNapCoroutine</c> from
/// sickness/happiness/temperature (Body.cs:2484-2498), but neither exposes the
/// chosen variant as a field; these two iterator prefixes run when the
/// coroutine is started (the same call-identity trick as
/// <see cref="BodyWorkoutPatch"/> on Body.DoWorkout) and store the wire
/// variant on a tiny <see cref="LocalNapTracker"/>. Render clones never call
/// TakeANap, so they never receive this tracker.
/// </summary>
internal static class BodyNapPatch
{
	// Scale the native recovery term, not sleepCycleSpeed: the latter also drains
	// energy while awake. The carried-body and host-model passes use this same method.
	[HarmonyPatch(typeof(Body), "HandleBody")]
	internal static class EnergyRecoveryPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var quality = AccessTools.Method(typeof(Body), nameof(Body.SleepQualityToRegen));
			var recovery = code.Single(op => op.Calls(quality));
			recovery.opcode = OpCodes.Call;
			recovery.operand = AccessTools.Method(typeof(EnergyRecoveryPatch), nameof(Recovery));
			return code;
		}

		private static float Recovery(Body body, Body.SleepQuality quality) =>
			body.SleepQualityToRegen(quality) * (PatchBridge.Sleep?.EnergyRecoveryRate(body) ?? 1f);
	}

	private static void Mark(Body body, byte napVariant)
	{
		if (body.GetComponentInParent<RemoteBodyDriver>() != null
			|| CarriedBodyDriver.IsCarrying(body)) // Unity objects — ==
		{
			return;
		}

		var tracker = body.GetComponent<LocalNapTracker>();
		if (tracker == null) // Unity object — ==
		{
			tracker = body.gameObject.AddComponent<LocalNapTracker>();
		}

		tracker.NapVariant = napVariant;
		tracker.VoluntaryNap = true;
	}

	[HarmonyPatch(typeof(Body), nameof(Body.WakeUp))]
	internal static class ClearVoluntaryNapPatch
	{
		private static void Postfix(Body __instance)
		{
			var tracker = __instance.GetComponent<LocalNapTracker>();
			if (tracker != null) // Unity object — ==
			{
				tracker.VoluntaryNap = false;
			}
		}
	}

	[HarmonyPatch(typeof(Body), "NapCoroutine")]
	internal static class NapCoroutinePatch
	{
		private static void Prefix(Body __instance) => Mark(__instance, NapPresentation.Normal);
	}

	[HarmonyPatch(typeof(Body), "AltNapCoroutine")]
	internal static class AltNapCoroutinePatch
	{
		private static void Prefix(Body __instance) => Mark(__instance, NapPresentation.Alt);
	}
}
