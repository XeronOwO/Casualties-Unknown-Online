using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(DrillPod), nameof(DrillPod.OnUse))]
internal static class DrillPodOnUsePatch
{
	private static bool Prefix(DrillPod __instance) => PatchBridge.LayerAdvance?.HandleOrdinaryPodRepair(__instance) != true;
}
