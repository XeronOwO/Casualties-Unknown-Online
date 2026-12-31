using System;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One open request per continuous visit, including when access is refused.</summary>
internal sealed class DragOpenHover(float duration = 0.25f)
{
	private float _x;
	private float _y;
	private ulong? _target;
	private float _enteredAt;

	// The first frame belongs to the hover even though progress is still zero.
	internal bool Pending => _target.HasValue && Progress < 1f;
	internal float Progress { get; private set; }

	internal bool Advance(ulong target, float now, float x = 0f, float y = 0f)
	{
		// Measure displacement from the start of the dwell, not just the previous frame.
		var dx = x - _x;
		var dy = y - _y;
		if (_target != target || now < _enteredAt || dx * dx + dy * dy > 9f)
		{
			_x = x;
			_y = y;
			_target = target;
			_enteredAt = now;
			Progress = 0f;
			return false;
		}

		if (Progress >= 1f)
		{
			return false;
		}

		Progress = Math.Min(1f, (now - _enteredAt) / duration);
		return Progress >= 1f;
	}

	internal void Reset()
	{
		_target = null;
		Progress = 0f;
	}
}
