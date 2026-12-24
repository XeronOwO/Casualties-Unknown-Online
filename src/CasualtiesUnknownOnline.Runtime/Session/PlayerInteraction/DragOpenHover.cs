using System;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>One open request per continuous visit, including when access is refused.</summary>
internal sealed class DragOpenHover
{
	private const float Duration = 0.25f;
	private ulong? _target;
	private float _enteredAt;

	internal float Progress { get; private set; }

	internal bool Advance(ulong target, float now)
	{
		if (_target != target || now < _enteredAt)
		{
			_target = target;
			_enteredAt = now;
			Progress = 0f;
			return false;
		}

		if (Progress >= 1f)
		{
			return false;
		}

		Progress = Math.Min(1f, (now - _enteredAt) / Duration);
		return Progress >= 1f;
	}

	internal void Reset()
	{
		_target = null;
		Progress = 0f;
	}
}
