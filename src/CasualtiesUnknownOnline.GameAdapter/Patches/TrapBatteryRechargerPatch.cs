using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Online use is an intent. The native Update still owns the charging formula.</summary>
[HarmonyPatch(typeof(BatteryRecharger), "OnUse")]
internal static class TrapBatteryRechargerPatch
{
	private static bool Prefix(BatteryRecharger __instance) => PatchBridge.BatteryCharger?.HandleBatteryInsert(__instance) != true;

	[HarmonyPatch(typeof(BatteryRecharger), "Start")]
	internal static class StartPatch
	{
		private static void Postfix(BatteryRecharger __instance) => PatchBridge.BatteryCharger?.OnBatteryChargerStarted(__instance);
	}

	[HarmonyPatch(typeof(BatteryRecharger), "Update")]
	internal static class ChargePatch
	{
		private static void Prefix(BatteryRecharger __instance) => PatchBridge.BatteryCharger?.ReconcileBatterySlots(__instance);

		private static void Postfix(BatteryRecharger __instance) => PatchBridge.BatteryCharger?.RecordBatteryCharge(__instance);
	}
}
