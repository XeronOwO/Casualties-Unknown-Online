using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The title can appear under an already open modal. Guard the native input path on
/// those late buttons without walking the entire world each frame to look for them.
/// </summary>
[HarmonyPatch(typeof(AdaptiveButton), "Update")]
internal static class AdaptiveButtonInputPatch
{
	private static bool Prefix(AdaptiveButton __instance) =>
		PatchBridge.SessionSurface is not { IsOnlineUiModalOpen: true } || OnlineUiSurfaceMarker.IsInside(__instance);
}
