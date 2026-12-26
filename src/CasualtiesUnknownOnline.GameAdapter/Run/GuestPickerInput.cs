using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>The press that opened Play must never land on a newly visible portrait or confirmation.</summary>
internal sealed class GuestPickerInput : MonoBehaviour, ICanvasRaycastFilter
{
	private int _opened;

	private void OnEnable() => _opened = Time.frameCount;

	public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera) => Time.frameCount != _opened;
}
