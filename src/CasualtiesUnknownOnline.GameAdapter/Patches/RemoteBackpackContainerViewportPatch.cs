using System;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The native container is a child of the radial menu. Its default offset is safe near the
/// screen centre, but the remote ring follows a teammate instead. Fit only the container to
/// the viewport after the native layout pass; the ring and its use/drop targets stay put.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleRadialMenu")]
internal static class RemoteBackpackContainerViewportPatch
{
	private static readonly Vector3[] Corners = new Vector3[4];

	private static void Postfix(PlayerCamera __instance)
	{
		DragTargetIndicator.Apply(__instance);

		if ((RemoteBackpackView.FocusedBody == null && RemoteBackpackView.ClosingBody == null)
			|| __instance.tradeMenu.activeSelf || __instance.currentContainer == null
			|| __instance.containerMenu.transform is not RectTransform panel || !panel.gameObject.activeInHierarchy)
		{
			return;
		}

		// The native header is a separate rect above the panel background. Native grid cells can
		// also overhang that background, so include the cells instead of assuming a panel size.
		var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
		var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
		Include(panel, ref min, ref max);
		if (__instance.containerText.transform.parent is RectTransform header)
		{
			Include(header, ref min, ref max);
		}

		foreach (var slot in __instance.containerUnloadButtons)
		{
			if (slot != null && slot.transform is RectTransform rect && slot.activeInHierarchy)
			{
				Include(rect, ref min, ref max);
			}
		}

		// This native canvas is screen-space overlay. The native pass resets the offset on the
		// next frame, so fitting never drifts and restores the normal layout when it fits again.
		panel.position += new Vector3(FitAxis(min.x, max.x, Screen.width), FitAxis(min.y, max.y, Screen.height), 0f);
	}

	private static void Include(RectTransform rect, ref Vector2 min, ref Vector2 max)
	{
		rect.GetWorldCorners(Corners);
		foreach (var corner in Corners)
		{
			min = Vector2.Min(min, corner);
			max = Vector2.Max(max, corner);
		}
	}

	// If content cannot fit at native scale, keep its top/right edge (the container header
	// and first row are at the top) available rather than oscillating between the two edges.
	internal static float FitAxis(float min, float max, float viewport) => Math.Min(Math.Max(0f, -min), viewport - max);
}
