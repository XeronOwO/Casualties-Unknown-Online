using System;
using System.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>Attribute a long gap between consecutive game updates without retaining payloads or player data.</summary>
internal sealed class SessionFrameTiming
{
	internal readonly record struct Stall(double GapMs, double UpdateMs, double PacketMs, NetMsg? Longest,
		double LongestMs, NetMsg? Heaviest, double GroupMs, int Messages, int Collections,
		double? ToLateEndMs, double? AfterLateMs, int FixedSteps, double? FixedSpanMs, double? AfterFixedMs);

	private SessionRole _role;
	private long _start;
	private long _update;
	private long? _lateEnd;
	private int _fixedSteps;
	private long _firstFixed;
	private long _lastFixed;
	private long _packets;
	private long _longest;
	private readonly long[] _byType = new long[256];
	private long _group;
	private NetMsg? _heaviest;
	private int _messages;
	private NetMsg? _message;
	private int _collections;

	internal bool Recording { get; private set; }

	internal Stall? Begin(SessionRole role, long now, int collections)
	{
		Stall? report = null;
		if (role != SessionRole.None && role == _role && !Recording)
		{
			var gap = Milliseconds(now - _start);
			if (gap >= 100)
			{
				// The interval between successive FixedUpdate callbacks includes
				// other scripts and engine work. It is not a physics CPU timer.
				report = new Stall(gap, Milliseconds(_update), Milliseconds(_packets), _message,
					Milliseconds(_longest), _heaviest, Milliseconds(_group), _messages,
					collections - _collections,
					_lateEnd is { } end ? Milliseconds(end - _start - _update) : null,
					_lateEnd is { } late ? Milliseconds((_fixedSteps > 0 ? _firstFixed : now) - late) : null,
					_fixedSteps,
					_fixedSteps > 0 ? Milliseconds(_lastFixed - _firstFixed) : null,
					_fixedSteps > 0 ? Milliseconds(now - _lastFixed) : null);
			}
		}

		_role = role;
		Recording = role != SessionRole.None;
		_start = now;
		_collections = collections;
		if (_messages > 0)
		{
			Array.Clear(_byType, 0, _byType.Length);
		}
		_update = _packets = _longest = _group = 0;
		_lateEnd = null;
		_fixedSteps = 0;
		_messages = 0;
		_heaviest = null;
		_message = null;
		return report;
	}

	internal void Record(NetMsg message, long elapsed)
	{
		_messages++;
		_packets += elapsed;
		var total = _byType[(byte)message] += elapsed;
		if (total > _group)
		{
			_group = total;
			_heaviest = message;
		}

		if (elapsed > _longest)
		{
			_longest = elapsed;
			_message = message;
		}
	}

	internal void End(long now)
	{
		_update = now - _start;
		Recording = false;
	}

	internal void EndLateUpdate(long now) => _lateEnd = now;

	internal void BeginFixedUpdate(long now)
	{
		if (_fixedSteps == 0)
		{
			_firstFixed = now;
		}

		_lastFixed = now;
		_fixedSteps++;
	}

	private static double Milliseconds(long ticks) => ticks * 1000d / Stopwatch.Frequency;
}
