using System;

namespace CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;

/// <summary>
/// Keeps a periodic send on its configured cadence when frame updates arrive after a deadline.
/// At most one send is admitted per call; missed periods are skipped without shifting later
/// deadlines or producing a catch-up burst.
/// </summary>
internal sealed class PeriodicSendSchedule
{
	private bool _initialized;
	private int _nextDueTick;

	internal bool IsDue(long nowMs) =>
		!_initialized || unchecked((int)nowMs - _nextDueTick) >= 0;

	internal void ScheduleNext(long nowMs, long intervalMs)
	{
		if (intervalMs <= 0 || intervalMs > int.MaxValue)
		{
			throw new ArgumentOutOfRangeException(nameof(intervalMs));
		}

		var now = (int)nowMs;
		if (!_initialized)
		{
			_initialized = true;
			_nextDueTick = unchecked(now + (int)intervalMs);
			return;
		}

		var elapsed = unchecked(now - _nextDueTick);
		if (elapsed < 0)
		{
			throw new InvalidOperationException("The next send can only be scheduled after its deadline.");
		}

		var periodsToAdvance = elapsed / intervalMs + 1;
		_nextDueTick = unchecked(_nextDueTick + (int)(periodsToAdvance * intervalMs));
	}
}
