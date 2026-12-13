using System.Collections.Generic;
using HarmonyLib;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Read the same hits as a release, after the drag has selected a backpack and the game has painted the ring.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleWhileDragging")]
internal static class PlayerCameraDragUseCuePatch
{
	[HarmonyPriority(Priority.Last)]
	private static void Postfix(PlayerCamera __instance, List<RaycastResult> uiCasts) =>
		PatchBridge.DragUseCue?.UpdateDragUseCue(__instance.dragItem, uiCasts);
}
