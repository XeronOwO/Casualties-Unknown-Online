using System;

namespace CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;

/// <summary>
/// Keeps a periodic send on its configured cadence when frame updates arrive after a deadline.
/// At most one send is admitted per call; missed periods are skipped without shifting later
/// deadlines or producing a catch-up burst.
/// </summary>
internal sealed class PeriodicSendSchedule
{
	private int _unitsPerMs;
	private int _nextDueTick;
	private long _rounding;

	internal bool IsDue(long nowMs) =>
		_unitsPerMs == 0 || unchecked((int)nowMs - _nextDueTick) >= 0;

	internal void Reset() => _unitsPerMs = 0;

	internal bool TryTake(long nowMs, AdaptiveStreamRateService rates, AdaptiveStreamId stream, ulong peer)
	{
		if (!IsDue(nowMs))
		{
			return false;
		}

		if (AdaptiveStreamCatalog.TryGet(stream, out var profile) && profile.BaseIntervalMs > 0)
		{
			ScheduleNext(nowMs, rates.GetEffectiveIntervalMs(stream, peer));
		}
		else
		{
			ScheduleFrequency(nowMs, rates.GetEffectiveHz(stream, peer));
		}

		return true;
	}

	internal void ScheduleFrequency(long nowMs, int hz)
	{
		if (hz <= 0 || hz > 1000)
		{
			throw new ArgumentOutOfRangeException(nameof(hz));
		}

		Advance(nowMs, 1000, hz);
	}

	internal void ScheduleNext(long nowMs, long intervalMs)
	{
		if (intervalMs <= 0 || intervalMs > int.MaxValue)
		{
			throw new ArgumentOutOfRangeException(nameof(intervalMs));
		}

		Advance(nowMs, intervalMs, 1);
	}

	// An Hz period is exactly 1000 units at Hz units per millisecond. The next tick
	// rounds up so it never fires early. Charge the fraction back on the next send.
	private void Advance(long nowMs, long period, int unitsPerMs)
	{
		var now = (int)nowMs;
		var elapsed = _unitsPerMs == 0 ? 0 : unchecked(now - _nextDueTick);
		if (elapsed < 0)
		{
			throw new InvalidOperationException("The next send can only be scheduled after its deadline.");
		}

		var late = _unitsPerMs == unitsPerMs ? (long)elapsed * unitsPerMs + _rounding : 0;
		var remaining = period - (late % period);
		var delay = (remaining + unitsPerMs - 1) / unitsPerMs;
		_rounding = delay * unitsPerMs - remaining;
		_nextDueTick = unchecked(now + (int)delay);
		_unitsPerMs = unitsPerMs;
	}
}
