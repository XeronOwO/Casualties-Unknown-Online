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
		BlocksInteraction || StoryCoversWorld(camera) ||
		camera != null && (camera.radialOpen || Visible(camera.containerMenu) || HasPlayerPanel(camera));

	internal static bool StoryCoversWorld(PlayerCamera? camera)
	{
		var world = WorldGeneration.world;
		// Descent clears cutsceneActive before the fade has given way to loading.
		// The previous page still fills the screen during this handoff.
		if (world == null)
		{
			return false;
		}
		if (world.generatingWorld || HarmonyTraverse.IsRegenerating() || Visible(world.loadingObject))
		{
			return true;
		}
		return world.cutsceneActive && (!SpectatorPresentationGate.IsActive || ScrollableText.textExists
			|| world.cutsceneUnder != null && Visible(world.cutsceneUnder.gameObject)
			|| camera != null && camera.endScreen != null && Visible(camera.endScreen.gameObject));
	}

	private static bool Visible(GameObject? panel) => panel != null && panel.activeInHierarchy;
}
