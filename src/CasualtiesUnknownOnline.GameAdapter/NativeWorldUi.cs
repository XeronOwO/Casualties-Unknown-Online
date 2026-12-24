using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>The game's own panels sit below the CUO canvas but above world gestures and labels.</summary>
internal static class NativeWorldUi
{
	internal static bool HasPlayerPanel(PlayerCamera camera) =>
		Visible(camera.woundView) || Visible(camera.craftingPanel) || Visible(camera.tradeMenu)
		|| Visible(camera.itemCustomizer) || Visible(camera.gunMenu);

	internal static bool BlocksInteraction =>
		PauseHandler.paused || ConsoleScript.instance != null && ConsoleScript.instance.active ||
		MinigameBase.main != null && MinigameBase.main.currentMinigame != null || LiquidTransfer.instance != null;

	internal static bool CoversWorld(PlayerCamera? camera) =>
		BlocksInteraction ||
		camera != null && (camera.radialOpen || Visible(camera.containerMenu) || HasPlayerPanel(camera));

	private static bool Visible(GameObject? panel) => panel != null && panel.activeInHierarchy;
}
