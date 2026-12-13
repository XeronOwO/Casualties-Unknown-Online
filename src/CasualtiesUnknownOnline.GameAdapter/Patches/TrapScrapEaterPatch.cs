using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// In a session let the host commit the whole payment before changing the item or the machine.
/// </summary>
internal static class TrapScrapEaterPatch
{
	[HarmonyPatch(typeof(ScrapEaterScript), nameof(ScrapEaterScript.OnUse))]
	internal static class UsePatch
	{
		private static bool Prefix(ScrapEaterScript __instance) => PatchBridge.ScrapEater?.HandleScrapPayment(__instance) != true;
	}

	[HarmonyPatch(typeof(ScrapEaterScript), "Start")]
	internal static class StartPatch
	{
		private static void Postfix(ScrapEaterScript __instance) => PatchBridge.ScrapEater?.OnScrapEaterStarted(__instance);
	}
}
