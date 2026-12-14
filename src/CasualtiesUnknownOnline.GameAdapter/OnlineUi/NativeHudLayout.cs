using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>The game's overlay canvas uses screen pixels with its origin at the lower left.</summary>
internal static class NativeHudLayout
{
	private static readonly Vector3[] Corners = new Vector3[4];

	internal static float LowerLeftHeight()
	{
		var camera = PlayerCamera.main;
		if (camera == null || camera.mainCanvas == null || !camera.mainCanvas.isActiveAndEnabled)
		{
			return 0f;
		}

		var health = camera.woundButton != null ? Top(camera.woundButton.rectTransform) : 0f;
		var craft = camera.craftButton != null && camera.craftButton.transform is RectTransform button ? Top(button) : 0f;
		return Mathf.Max(health, craft);
	}

	private static float Top(RectTransform control)
	{
		if (!control.gameObject.activeInHierarchy)
		{
			return 0f;
		}

		var rect = Bounds(control);
		return rect.xMax > 0 && rect.xMin < Screen.width / 2f && rect.yMax > 0 && rect.yMax < Screen.height / 2f ? rect.yMax : 0f;
	}

	internal static Rect Bounds(RectTransform rect)
	{
		rect.GetWorldCorners(Corners);
		Vector2 min = Corners[0];
		var max = min;
		for (var i = 1; i < Corners.Length; i++)
		{
			min = Vector2.Min(min, Corners[i]);
			max = Vector2.Max(max, Corners[i]);
		}

		return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
	}
}
