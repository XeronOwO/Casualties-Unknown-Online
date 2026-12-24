using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>Redirect the single native outline only on the frame that selected a remote body.</summary>
internal static class DragTargetIndicator
{
	private static int _frame = -1;
	private static Vector3 _position;
	private static float _opacity;

	internal static void Show(Body body, float progress)
	{
		_frame = Time.frameCount;
		_position = body.transform.position;
		_opacity = 0.3f + (0.7f * progress);
	}

	// HandleRadialMenu paints the local character after HandleWhileDragging. Keep that default
	// intact for a local hit, a released drag and every frame without a new remote preview.
	internal static void Apply(PlayerCamera camera)
	{
		if (_frame != Time.frameCount || camera.dragItem == null || camera.playerDragIndicator == null
			|| (camera.radialOpen && !RemoteBackpackView.IsOpen))
		{
			return;
		}

		var outline = camera.playerDragIndicator;
		outline.transform.position = _position;
		outline.color = new Color(1f, 1f, 1f, _opacity);
		outline.enabled = true;
	}
}
