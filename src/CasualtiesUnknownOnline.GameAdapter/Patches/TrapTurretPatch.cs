using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Report native acquisition time, including the extra delay for a turret outside the triggering view.</summary>
internal static class TrapTurretPatch
{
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
