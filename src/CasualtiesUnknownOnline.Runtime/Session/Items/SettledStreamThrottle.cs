using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Send motion and its final resting point immediately for this peer. A one-second
/// refresh realigns everything at rest, independent of the local motion frequency.</summary>
internal sealed class SettledStreamThrottle
{
	private readonly PeriodicSendSchedule _refresh = new();
	private bool _settledRound;
	private readonly HashSet<ulong> _settledItems = [];

	internal int SettledCount => _settledItems.Count;

	internal void Reset()
	{
		_refresh.Reset();
		_settledRound = false;
		_settledItems.Clear();
	}

	internal void BeginPump(long nowMs)
	{
		_settledRound = _refresh.IsDue(nowMs);
		if (_settledRound)
		{
			_refresh.ScheduleNext(nowMs, 1000);
		}
	}

	internal bool ShouldSend(ulong itemId, bool settled)
	{
		if (!settled)
		{
			_settledItems.Remove(itemId);
			return true;
		}

		return _settledItems.Add(itemId) || _settledRound; // edge || 1 Hz round
	}
}
