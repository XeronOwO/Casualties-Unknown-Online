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
	private static bool Prefix(PlayerCamera __instance, List<RaycastResult> uiCasts)
	{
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
		// The native pass would also open the local inventory over a body collider.
		// That second ring consumes the next WoundViewButton press.
		return PatchBridge.Impl?.UpdateTeammateWheel(__instance.dragItem, !ownUi && !overDestination, Input.mousePosition) != true;
	}
}
