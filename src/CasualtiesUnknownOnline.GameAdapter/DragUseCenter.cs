using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// The displayed backpack's centre is the USE/WEAR target (user ruling 2026-10-23). The hit test is the native
/// GEOMETRY — the guard the game's own <c>PlayerCamera.TryPerformRadialAction</c> applies to the pointer: the ring
/// has finished opening and the pointer is inside the centre circle. The visible graphic is not a hit test:
/// its rectangular raycast bounds also include the corners outside the circle.
/// </summary>
internal static class DragUseCenter
{
	internal static bool IsUnderPointer(PlayerCamera? camera)
	{
		if (camera == null) // Unity object — ==
		{
			return false;
		}

		if (camera.radialMenu == null || camera.radialCircle == null) // Unity objects — ==
		{
			return false;
		}

		if (camera.radialMenu.localScale.x <= PlayerCamera.inventoryUseLeniency || PlayerCamera.uiScale <= 0f)
		{
			return false;
		}

		// The REAL pointer, and nothing staged: a batch moves the pointer itself through the acceptance channel's virtual mouse
		// (`src/CasualtiesUnknownOnline.Acceptance/VirtualInput.cs`, the batch-only assembly that patches `Input.mousePosition`), so this guard needs no seam of its own. The staged-pointer
		// seam that used to live here was removed with `todo/the-acceptance-channel-replaces-its-staged-pointer.md`: a guard that answers a position the
		// game never had is a weaker instrument than one that answers the game's own read.
		var pointer = (Vector2)Input.mousePosition;
		var distance = Vector2.Distance(pointer, camera.radialCircle.transform.position) / PlayerCamera.uiScale;
		return distance < camera.radialCircle.rectTransform.sizeDelta.x * 0.5f;
	}
}
