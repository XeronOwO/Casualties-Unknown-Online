using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Only the local scanner may speak or set and clear the local chip indicator.</summary>
internal static class NanoTechScannerPatches
{
	[HarmonyPatch(typeof(NanoTechScanner), "Update")]
	internal static class UpdatePatch
	{
		private static bool Prefix(NanoTechScanner __instance) => !RemoteDragProxyQuery.IsProxy(__instance);
	}

	[HarmonyPatch(typeof(NanoTechScanner), "OnDestroy")]
	internal static class DestroyPatch
	{
		private static bool Prefix(NanoTechScanner __instance) => !RemoteDragProxyQuery.IsProxy(__instance);
	}
}
