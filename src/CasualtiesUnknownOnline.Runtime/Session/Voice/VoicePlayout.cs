using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Voice;

/// <summary>One talker's network queue. Delay decoding by two frames to reorder a short burst.</summary>
internal sealed class VoicePlayout
{
	internal const int Rate = 24000;
	internal const int Duration = 20;
	internal const int Samples = Rate * Duration / 1000;
	private const int Depth = 8;
	private readonly Dictionary<uint, byte[]> _queue = [];
	private ulong _stream;
	private uint _next;
	private uint _latest;
	private long _due;
	private bool _started;
	internal bool ResetDecoder { get; private set; }

	internal void Push(VoiceFrameMsg frame, long now)
	{
		var number = frame.Number;
		if (frame.Stream < _stream || (frame.Stream == _stream && _started && number < _next))
		{
			return;
		}
		if (frame.Stream != _stream || (long)number - _next >= Depth || (_queue.Count == 0 && now - _due > 120))
		{
			_queue.Clear();
			_next = _latest = number;
			_stream = frame.Stream;
			_started = false;
			ResetDecoder = true;
			_due = now + 2 * Duration;
		}
		if ((long)_latest - number >= Depth)
		{
			return;
		}
		_next = Math.Min(number, _next);
		_latest = Math.Max(number, _latest);
		_queue[number] = frame.Audio;
	}

	// A missing frame between known packets requests Opus loss concealment. Silence after release is unbounded.
	internal bool TryTake(long now, out byte[] audio, out bool reset)
	{
		reset = false;
		audio = [];
		// Once primed, give the mixer up to two contiguous frames ahead. Keep a gap open
		// for reordered data until its playback deadline approaches.
		var lead = !_started ? 0 : _queue.ContainsKey(_next) ? 2 * Duration : Duration;
		if (_queue.Count == 0 || now + lead < _due)
		{
			return false;
		}
		if (now - _due >= Depth * Duration)
		{
			_queue.Clear();
			ResetDecoder = true;
			return false;
		}
		if (_queue.TryGetValue(_next, out var data))
		{
			audio = data;
			_queue.Remove(_next);
		}
		reset = ResetDecoder;
		ResetDecoder = false;
		_started = true;
		_next++;
		_due += Duration;
		return true;
	}
}
