using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session;

/// <summary>Count regular stream updates between a state change and the next periodic sample.</summary>
internal sealed class StreamLogWindow<T> where T : struct
{
	internal const int IntervalMs = 30_000;
	private int? _last;
	private T _state;
	private int _held;

	internal bool TryLog(T state, int nowMs, out int suppressed, bool force = false)
	{
		if (!force && _last is int start && unchecked((uint)(nowMs - start)) < IntervalMs
			&& EqualityComparer<T>.Default.Equals(state, _state))
		{
			suppressed = ++_held;
			return false;
		}

		suppressed = Reset();
		_last = nowMs;
		_state = state;
		return true;
	}

	internal int Reset()
	{
		var count = _held;
		_held = 0;
		_state = default;
		_last = null;
		return count;
	}
}
