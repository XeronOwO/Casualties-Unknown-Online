using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Captures which nap coroutine the local body started. <c>Body.TakeANap</c>
/// chooses <c>NapCoroutine</c> or <c>AltNapCoroutine</c> from
/// sickness/happiness/temperature (Body.cs:2773-2787), but neither exposes the
/// chosen variant as a field; these two iterator prefixes run when the
/// coroutine is started (the same call-identity trick as
/// <see cref="BodyWorkoutPatch"/> on Body.DoWorkout) and store the wire
/// variant on a tiny <see cref="LocalNapTracker"/>. Render clones never call
/// TakeANap, so they never receive this tracker.
/// </summary>
internal static class BodyNapPatch
{
	// The wound panel, sleeping bag (before wear) and trader all check this
	// property. Exhaustion and forced sleep do not ask for permission to nap.
	[HarmonyPatch(typeof(Body), "get_canTakeNap")]
	internal static class RiderNapPatch
	{
		private static void Postfix(Body __instance, ref bool __result)
		{
			if (__result && CarriedBodyDriver.IsCarrying(__instance) && PatchBridge.Sleep?.AllowsRiderNap(__instance) == false)
			{
				__result = false;
			}
		}
	}

	// Trader rest is also a choice. It sets the quality directly instead of
	// starting a nap coroutine. A refused trade must not mark the next sleep.
	[HarmonyPatch(typeof(TraderScript), nameof(TraderScript.DoRest))]
	internal static class TraderRestPatch
	{
		private static bool Prefix(TraderScript __instance, out Body? __state)
		{
			var body = PlayerCamera.main?.body;
			__state = body != null && !body.sleeping ? body : null;
			return PatchBridge.Impl is not { IsSessionActive: true } || World.TraderAccess.CanReach(PlayerCamera.main, __instance);
		}

		private static void Postfix(Body? __state)
		{
			if (__state != null && __state.sleeping)
			{
				Mark(__state, NapPresentation.Normal);
			}
		}
	}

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

			// Only the sleeping branch moves happiness toward neutral here.
			// The independent once-per-second normalization lives in HandlePeriodicChecks.
			var move = AccessTools.Method(typeof(Mathf), nameof(Mathf.MoveTowards));
			var mood = AccessTools.Field(typeof(Body), nameof(Body.happiness));
			var step = Enumerable.Range(0, code.Count - 1)
				.Single(i => code[i].Calls(move) && code[i + 1].StoresField(mood));
			code[step].operand = AccessTools.Method(typeof(EnergyRecoveryPatch), nameof(MoodRecovery));
			code.Insert(step, new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[step]));
			return code;
		}

		private static float Recovery(Body body, Body.SleepQuality quality) =>
			body.SleepQualityToRegen(quality) * Rate(body);

		private static float MoodRecovery(float current, float target, float step, Body body) =>
			Mathf.MoveTowards(current, target, current < target ? step * Rate(body) : step);

		private static float Rate(Body body) => PatchBridge.Sleep?.EnergyRecoveryRate(body) ?? 1f;
	}

	private static void Mark(Body body, byte napVariant)
	{
		if (body.GetComponentInParent<RemoteBodyDriver>() != null) // Unity objects — ==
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
