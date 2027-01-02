using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Report native acquisition time, including the extra delay for a turret outside the triggering view.</summary>
internal static class TrapTurretPatch
{
	[HarmonyPatch(typeof(GunmineScript), "OnWillRenderObject")]
	internal static class GunMinePatch
	{
		private static void Prefix(GunmineScript __instance, out float __state) => __state = __instance.cooldown;

		private static void Postfix(GunmineScript __instance, float __state)
		{
			if (__instance.cooldown > __state)
			{
				PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.GunMineFired, __instance.transform.position, 0);
			}
		}
	}

	[HarmonyPatch(typeof(TurretScript), "Update")]
	internal static class WarningPatch
	{
		private static void Prefix(TurretScript __instance, out bool __state) => __state = __instance.didBeep;

		private static void Postfix(TurretScript __instance, bool __state)
		{
			if (!__instance.didBeep || __state)
			{
				return; // not the warning frame (didBeep just flipped)
			}

			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.TurretFired, __instance.transform.position,
				TurretReplayTimeline.EncodeWarning(Traverse.Create(__instance).Field("beepTime").GetValue<float>()));
		}
	}

	[HarmonyPatch(typeof(TurretScript), "Update")]
	internal static class SelfDestructPatch
	{
		// Sound.Play parents its one-shot source to follow. The countdown must end
		// with this turret, including when a remote hit removes it before detonation.
		internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var play = AccessTools.Method(typeof(Sound), nameof(Sound.Play),
				[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform),
					typeof(float), typeof(float), typeof(bool), typeof(bool)]);
			var countdown = code.Single(op => op.opcode == OpCodes.Ldstr && op.operand is "turretcount");
			var start = code.IndexOf(countdown);
			var call = code.FindIndex(start, op => op.Calls(play));
			// The remaining arguments after follow are volume, pitch, noReverb and ignoreMixer.
			var follow = call - 5;
			if (follow <= start || code[follow].opcode != OpCodes.Ldnull
				|| code.FindLastIndex(call, op => op.opcode == OpCodes.Ldstr) != start)
			{
				throw new InvalidOperationException("Unexpected turret countdown sound arguments.");
			}

			code[follow].opcode = OpCodes.Ldarg_0;
			var transform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
			code.Insert(follow + 1, new CodeInstruction(OpCodes.Call, transform));
			return code;
		}

		private static void Prefix(TurretScript __instance, out float __state) =>
			__state = Traverse.Create(__instance).Field("explodeCount").GetValue<float>();

		private static void Postfix(TurretScript __instance, float __state)
		{
			var now = Traverse.Create(__instance).Field("explodeCount").GetValue<float>();
			if (__state <= 0f || now != 0f)
			{
				return; // not the countdown-finished frame (explodeCount just reset)
			}

			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.TurretSelfDestructed, __instance.transform.position, 0);
		}
	}
}
