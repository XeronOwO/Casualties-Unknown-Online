using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesUnknownOnline.Music;

/// <summary>One device, one selection. Only the host advances the shared timeline, even for guest audio.</summary>
internal sealed class MusicShareService(bool hosting, ulong device, string id, IMusicOutput output,
	MusicTrack track, bool local, ulong supplier, MusicBudget upload, Func<double> clock, Action<ulong, ModValue> send)
{
	private const double InitialBuffer = 2;
	private readonly Dictionary<ulong, MusicDelivery> _listeners = [];
	private readonly MusicDelivery _upstream = new(upload);
	private readonly MusicBuffer _buffer = new(track);
	private readonly double _created = clock();
	private ulong _supplier = supplier;
	private double _start = double.PositiveInfinity;
	private double _readyAt = double.PositiveInfinity;
	private double _reportAt;
	private double _adjustAt;
	private double _roundTrip = double.PositiveInfinity;
	private double _clockDelta;
	private double _recovery = InitialBuffer;
	private double _lastStall = double.NegativeInfinity;
	private int _reported = -1;
	private long _lastEcho = -1;
	private bool _scheduled;

	internal ulong Device => device;
	internal string Id => id;
	internal bool Local => local;
	internal bool Finished { get; private set; }
	internal bool Playing => _scheduled && clock() >= _start;
	internal IMusicOutput Output => output;
	internal int Cached => _buffer.Count;
	internal int Pages => track.Pages;
	internal int Stalls { get; private set; }
	internal int CachedAtStart { get; private set; }
	internal double FirstOffset { get; private set; } = -1;

	internal void Join(ulong peer, MusicBudget budget) => _listeners[peer] = new MusicDelivery(budget);

	internal void Leave(ulong peer)
	{
		_listeners.Remove(peer);
		if (hosting && !local && _supplier == peer)
		{
			_supplier = 0;
			Finished = _buffer.Count < track.Pages;
		}
	}

	private int Want(double position) =>
		local || track.Installed ? -1 : _buffer.Need(track.PageAt(Math.Max(0, position)));

	internal void Receive(ulong sender, ModValue frame)
	{
		if (Finished)
		{
			return;
		}
		var now = clock();
		var kind = MusicWire.Text(frame, "kind");
		if (kind == MusicWire.Stop)
		{
			if (!hosting || (!local && sender == _supplier))
			{
				Finished = true;
			}
			return;
		}
		if (kind == MusicWire.Chunk && !local && (!hosting || sender == _supplier))
		{
			_buffer.Accept(frame);
		}
		else if (hosting && kind == MusicWire.Status && _listeners.TryGetValue(sender, out var listener)
			&& listener.Report(frame, now, track.Pages, true) && listener.Budget.Take(now, false))
		{
			var want = sender == _supplier ? Want(now - _start) : -1;
			send(sender, MusicWire.Signal(MusicWire.Sync, id, want, Millis(now),
				double.IsPositiveInfinity(_start) ? -1 : Millis(_start), MusicWire.Number(frame, "stamp")));
		}
		else if (!hosting && kind == MusicWire.Sync && _upstream.Report(frame, now, track.Pages, false))
		{
			Synchronize(frame, now);
		}
	}

	private static long Millis(double value) => (long)(value * 1000);

	private void Synchronize(ModValue frame, double now)
	{
		var echo = MusicWire.Number(frame, "echo");
		var stamp = MusicWire.Number(frame, "stamp");
		var start = MusicWire.Number(frame, "start");
		var rtt = now - echo / 1000d;
		if (echo <= _lastEcho || rtt is < 0 or > 10 || stamp < 0)
		{
			return;
		}
		_lastEcho = echo;
		// Prefer the shortest path. A congested reliable queue must not shift an already running clock.
		if (rtt <= _roundTrip + 0.005)
		{
			_clockDelta = now - rtt / 2 - stamp / 1000d;
			_roundTrip = rtt;
		}
		if (start >= 0 && start - stamp is <= 3000 and >= -2400000)
		{
			_start = start / 1000d + _clockDelta;
		}
	}

	internal void Tick()
	{
		if (Finished)
		{
			return;
		}
		var now = clock();
		var elapsed = now - _start;
		if (elapsed >= track.Duration || (double.IsPositiveInfinity(_start) && now - _created > 30))
		{
			Finished = true;
			return;
		}

		output.Tick(_buffer, Math.Max(0, elapsed));
		if (output.Failed)
		{
			Finished = true;
			return;
		}
		var ready = output.BufferedUntil >= Math.Min(track.Duration, InitialBuffer);
		if (hosting)
		{
			foreach (var pair in _listeners)
			{
				if (pair.Key != _supplier)
				{
					pair.Value.Tick(now, device, id, _buffer, elapsed, pair.Key, send);
				}
			}
			if (double.IsPositiveInfinity(_start) && ready)
			{
				PlanStart(now);
			}
		}
		else
		{
			if (local)
			{
				_upstream.Tick(now, device, id, _buffer, elapsed, 0, send);
			}
			Report(now, ready, elapsed);
		}
		if (!double.IsPositiveInfinity(_start))
		{
			Follow(now, now - _start);
		}
	}

	private void PlanStart(double now)
	{
		_readyAt = Math.Min(_readyAt, now);
		var lead = _listeners.Count == 0 ? 0.08 : 0.55;
		foreach (var listener in _listeners.Values)
		{
			// A missing mod or a broken connection cannot delay the entire group indefinitely.
			if (!listener.Ready && now - _readyAt < 3.5)
			{
				return;
			}
			lead = Math.Max(lead, Math.Min(2.5, 0.35 + 1.6 * listener.RoundTrip));
		}
		_start = now + lead;
	}

	private void Report(double now, bool ready, double elapsed)
	{
		var want = Want(elapsed);
		if ((now < _reportAt && want - _reported < 2) || !upload.Take(now, false))
		{
			return;
		}
		_reported = want;
		var syncing = double.IsPositiveInfinity(_start) || !_scheduled;
		var supplying = local && _buffer.Count != track.Pages;
		_reportAt = now + (syncing ? 0.15 : supplying ? 0.4 : 1.25);
		send(0, MusicWire.Signal(MusicWire.Status, id, want, Millis(now), ready ? 1 : 0,
			double.IsPositiveInfinity(_roundTrip) ? -1 : Millis(_roundTrip)));
	}

	private void Follow(double now, double elapsed)
	{
		var available = output.BufferedUntil;
		if (_scheduled && elapsed >= available && available < track.Duration)
		{
			output.Pause();
			_scheduled = false;
			_recovery = now - _lastStall < 15 ? Math.Min(5, _recovery + 1) : InitialBuffer;
			_lastStall = now;
			_reportAt = now;
			Stalls++;
		}
		if (!_scheduled)
		{
			var delay = Math.Max(0.06, -elapsed);
			var offset = Math.Max(0, elapsed + delay);
			if (offset >= track.Duration || available < Math.Min(track.Duration, offset + _recovery))
			{
				return;
			}
			if (FirstOffset < 0)
			{
				FirstOffset = offset;
				CachedAtStart = _buffer.Count;
			}
			output.Schedule(offset, delay);
			_scheduled = true;
			_adjustAt = now + delay + 0.4;
		}
		else if (now >= _adjustAt)
		{
			_adjustAt = now + 0.35;
			output.Correct(elapsed);
		}
	}

	internal void Close(bool notify)
	{
		if (notify)
		{
			var stop = MusicWire.Signal(MusicWire.Stop, id);
			if (hosting)
			{
				foreach (var peer in _listeners.Keys)
				{
					send(peer, stop);
				}
			}
			else if (local)
			{
				send(0, stop);
			}
		}
		output.Clear();
		_listeners.Clear();
	}
}
