using System;

namespace CasualtiesCraft;

internal struct ChargeFuse
{
	private float _remaining;
	internal bool Armed { get; private set; }
	internal bool Finished { get; private set; }

	internal bool Press()
	{
		if (Armed || Finished)
		{
			return false;
		}
		Armed = true;
		_remaining = 0.8f;
		return true;
	}

	internal bool Tick(float seconds)
	{
		if (!Armed || Finished || !float.IsFinite(seconds) || seconds <= 0f)
		{
			return false;
		}
		_remaining = Math.Max(0f, _remaining - seconds);
		return _remaining == 0f && Finish();
	}

	internal bool Finish()
	{
		if (Finished)
		{
			return false;
		}
		Finished = true;
		return true;
	}
}
