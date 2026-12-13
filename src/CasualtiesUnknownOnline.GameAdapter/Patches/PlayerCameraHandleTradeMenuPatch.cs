using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The game centres the local ring at map edges and docks either inventory during a trade.
/// Only a free-standing remote ring follows its owner through the close animation.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleTradeMenu")]
internal static class PlayerCameraHandleTradeMenuPatch
{
	private static bool Prefix(PlayerCamera __instance) =>
		UseNativeAnchor(__instance.tradeMenu.activeSelf, RemoteBackpackView.IsOpen, __instance.radialOpen, RemoteBackpackView.ClosingBody != null);

	internal static bool UseNativeAnchor(bool trading, bool focused, bool radialOpen, bool closing) =>
		trading || (!focused && (radialOpen || !closing));
}
