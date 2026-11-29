using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(CargoDrillPod), nameof(CargoDrillPod.OnUse))]
internal static class CargoDrillPodUsePatch
{
	private static readonly AccessTools.FieldRef<CargoDrillPod, bool> Ready = AccessTools.FieldRefAccess<CargoDrillPod, bool>("didReady");
	private static readonly AccessTools.FieldRef<CargoDrillPod, bool> Started = AccessTools.FieldRefAccess<CargoDrillPod, bool>("started");

	// Keep the native examination and leave its latch available after a refused use.
	private static bool Prefix(CargoDrillPod __instance) =>
		!Ready(__instance) || Started(__instance) || (PatchBridge.LayerAdvance?.AllowCargoPodUse(__instance) ?? true);
}
