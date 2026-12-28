using System;

namespace CasualtiesCraft;

internal struct RebootTimer
{
	private int _wearer;
	private float _remaining;
	private float _repeatWindow;

	internal bool Tick(int wearer, bool unconscious, float seconds)
	{
		if (_wearer != wearer)
		{
			this = new RebootTimer { _wearer = wearer };
		}
		if (wearer == 0 || seconds <= 0f)
		{
			return false;
		}
		if (!unconscious)
		{
			_remaining = 0f;
			_repeatWindow = Math.Max(0f, _repeatWindow - seconds);
			return false;
		}
		if (_remaining == 0f)
		{
			_remaining = _repeatWindow > 0f ? 1f : 3f;
			_repeatWindow = 0f;
		}
		_remaining -= seconds;
		if (_remaining > 0f)
		{
			return false;
		}
		_remaining = 0f;
		_repeatWindow = 5f;
		return true;
	}
}
