using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The lab's torso artwork can sit above the cargo in the raycast during
/// extraction. The native minigame drops a held cargo when the top result
/// changes, even while the hand is still over the cargo itself.
/// </summary>
[HarmonyPatch(typeof(CargoMinigame), nameof(CargoMinigame.Update))]
internal static class CargoMinigameRaycastPatch
{
	private static void Prefix(CargoMinigame __instance, List<RaycastResult> uiCasts)
	{
		if (__instance.stage != 1 || uiCasts.Count < 2)
		{
			return;
		}

		var game = MinigameBase.main;
		var screen = game != null ? game.spawnedMiniGame : null;
		var cover = uiCasts[0].gameObject.transform;
		var cargo = uiCasts[1].gameObject.transform;
		if (screen != null && cover.parent == screen && cargo.parent == screen
			&& cover.name == "Torso" && cargo == screen.GetChild(0))
		{
			uiCasts.RemoveAt(0);
		}
	}
}
