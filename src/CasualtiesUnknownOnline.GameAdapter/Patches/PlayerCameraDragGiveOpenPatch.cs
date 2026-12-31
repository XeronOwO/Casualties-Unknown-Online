using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Keep ordinary inventory gestures local. Only a deliberate world hover offers destinations.</summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleWhileDragging")]
internal static class PlayerCameraDragGiveOpenPatch
{
	[HarmonyPriority(Priority.First)]
	private static bool Prefix(PlayerCamera __instance, List<RaycastResult> uiCasts, out bool __state)
	{
		__state = false;
		var mode = GiveGestureModePolicy.Read(__instance);
		var held = __instance.dragItem != null && Input.GetKey(KeyBinds.GetBind("iteminteract"));
		var ownUi = mode == GiveGestureMode.OwnUi;
		if (!held)
		{
			PatchBridge.Impl?.UpdateTeammateWheel(null);
			return true;
		}

		// Moving to a displayed slot ends the hover, but keeps the same drag and its recipient.
		var overDestination = mode == GiveGestureMode.DisplayedBackpack
			&& ((__instance.containerMenu != null && __instance.containerMenu.activeSelf) || DragGiveTargetResolver.OverSlot(uiCasts));
		var phase = PatchBridge.Impl?.UpdateTeammateWheel(__instance.dragItem, !ownUi && !overDestination, Input.mousePosition);
		__state = mode == GiveGestureMode.World && phase == DragWheelPhase.Hovering;
		return phase != DragWheelPhase.Choosing;
	}

	[HarmonyPriority(Priority.First)]
	private static void Postfix(PlayerCamera __instance, bool __state)
	{
		// Keep native pointer and drag image updates during the dwell. A body under the
		// same point must not open a local ring and claim the next frame as local UI.
		if (__state && __instance.radialOpen)
		{
			__instance.radialOpen = false;
		}
	}
}
