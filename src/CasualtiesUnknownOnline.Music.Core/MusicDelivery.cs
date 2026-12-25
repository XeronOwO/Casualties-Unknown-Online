using System;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Music;

/// <summary>Receiver-driven sliding window. Advancing the request skips a stale gap after an outage.</summary>
internal sealed class MusicDelivery(MusicBudget budget)
{
	private int _want = -1;
	private int _next;
	private double _retryAt;
	private double _sendAt;
	private double _advertiseAt;
	private long _stamp = -1;
	private double _lastReport;
	internal bool Ready { get; private set; }
	internal double RoundTrip { get; private set; }
	internal double LastSent { get; private set; }
	internal int Sent(double now)
	{
		LastSent = now;
		_sendAt = now + Math.Max(0.1, RoundTrip / 3);
		return _next++;
	}
	internal bool Connected => _stamp >= 0;
	internal MusicBudget Budget => budget;

	internal bool Report(ModValue frame, double now, int count, bool host)
	{
		var stamp = MusicWire.Number(frame, "stamp");
		var want = MusicWire.Number(frame, "want");
		if (stamp <= _stamp || want < -1 || want > count)
		{
			return false;
		}
		_stamp = stamp;
		_lastReport = now;
		if (host)
		{
			Ready = MusicWire.Number(frame, "start") == 1;
			var latency = MusicWire.Number(frame, "echo");
			if (latency is > 0 and < 5000)
			{
				RoundTrip = latency / 1000d;
			}
		}
		if (want != _want)
		{
			_want = (int)want;
			_next = Math.Max(_next, _want);
			_retryAt = now + Math.Max(0.6, RoundTrip * 2);
		}
		return true;
	}

	internal void Tick(double now, ulong device, string id, MusicBuffer buffer, double position, ulong peer, Action<ulong, ModValue> send)
	{
		if (Connected && now - _lastReport > 3)
		{
			// Re-advertise the clock instead of retransmitting the same stale window while nobody is listening.
			_stamp = -1;
			_want = -1;
			_next = 0;
			Ready = false;
		}
		if (!Connected && now >= _advertiseAt && budget.Take(now, false))
		{
			_advertiseAt = now + 0.45d;
			send(peer, MusicWire.Announce(device, id, buffer.Track));
		}
		if (_want < 0 || _want == buffer.Track.Pages || now < _sendAt)
		{
			return;
		}
		if (now >= _retryAt)
		{
			_next = _want;
			_retryAt = now + Math.Max(0.6, RoundTrip * 2);
		}
		// Bound each outstanding burst. Long round trips and lost acknowledgments slow the sender.
		if (_next >= _want + 4 || buffer[_next] is not { } page)
		{
			return;
		}
		budget.Queue(this, id, page, _next - (int)Math.Max(0, position));
	}
}
