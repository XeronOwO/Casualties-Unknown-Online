using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Only the local scanner may speak or set and clear the local chip indicator.</summary>
internal static class NanoTechScannerPatches
{
	[HarmonyPatch(typeof(PlayerCamera), "HandleDepthLine")]
	internal static class DepthLinePatch
	{
		private static void Prefix(PlayerCamera __instance)
		{
			if (__instance.chipHeight.HasValue && PatchBridge.Impl is { IsSessionActive: true })
			{
				// Each native scanner writes the same flag, including loose items. Resolve it once where the HUD reads it.
				__instance.techScannerHeld = HasLocalScanner(__instance.body);
			}
		}

		private static bool HasLocalScanner(Body body)
		{
			if (body == null || body.slots == null)
			{
				return false;
			}

			// The remote inventory view can redirect Body.GetItem. Only physical children of our own slots count.
			foreach (var slot in body.slots)
			{
				if (slot != null && slot.transform.childCount > 0
					&& slot.transform.GetChild(0).TryGetComponent<NanoTechScanner>(out var scanner)
					&& scanner.isActiveAndEnabled && !RemoteDragProxyQuery.IsProxy(scanner))
				{
					return true;
				}
			}
			return false;
		}
	}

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
