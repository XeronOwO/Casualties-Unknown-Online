using System;
using System.Diagnostics;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>
/// The watchdog owns the samples. Use elapsed time between actual heartbeats so
/// a single missing frame can affect at most one window, even during a long freeze.
/// </summary>
internal sealed class ProfileFrameRate(int minimum = ProfileFrameRate.DefaultMinimum, int dropPercent = ProfileFrameRate.DefaultDrop, int cap = 0)
{
	internal const int DefaultMinimum = 24;
	internal const int DefaultDrop = 50;
	internal const int MaximumSeconds = 30;
	private const int LearningWindows = 5;
	private const int SlowWindows = 3;
	private const int RecoveryWindows = 2;
	private readonly int _floor = cap > 0 ? Math.Min(minimum, cap * 4 / 5) : minimum;
	private readonly int[] _recent = new int[15];
	private readonly int[] _sorted = new int[15];
	private int _next;
	private int _count;
	private int _slow;
	private int _healthy;
	private long _start = -1;
	private int _frames;

	internal int Fps { get; private set; } = -1;
	internal int Typical { get; private set; }
	internal bool InEpisode { get; private set; }

	internal ProfileSlowdown? Observe(long heartbeat, int frames)
	{
		if (_start < 0)
		{
			BeginWindow(heartbeat, frames);
			return null;
		}

		var ticks = heartbeat - _start;
		if (ticks < Stopwatch.Frequency || frames == _frames)
		{
			return null;
		}

		Fps = (int)Math.Round(unchecked(frames - _frames) * (double)Stopwatch.Frequency / ticks);
		BeginWindow(heartbeat, frames);
		if (Fps < _floor || (dropPercent > 0 && Typical > 0 && Fps * 100 <= Typical * (100 - dropPercent)))
		{
			_healthy = 0;
			if (!InEpisode && ++_slow == SlowWindows)
			{
				InEpisode = true;
				return new ProfileSlowdown(Fps, Typical, _floor, dropPercent);
			}
			return null;
		}

		_slow = 0;
		if (InEpisode && ++_healthy < RecoveryWindows)
		{
			return null;
		}
		InEpisode = false;
		_recent[_next] = Fps;
		_next = (_next + 1) % _recent.Length;
		_count = Math.Min(_count + 1, _recent.Length);
		if (_count >= LearningWindows)
		{
			Array.Copy(_recent, _sorted, _count);
			Array.Sort(_sorted, 0, _count);
			Typical = (_sorted[(_count - 1) / 2] + _sorted[_count / 2]) / 2;
		}
		return null;
	}

	private void BeginWindow(long heartbeat, int frames)
	{
		_start = heartbeat;
		_frames = frames;
	}

	internal string? RecordingEnd(long start, long heartbeat, int frames)
	{
		Observe(heartbeat, frames);
		if (!InEpisode)
		{
			return "recovered";
		}

		// Use progress, not the watchdog clock. A full freeze still needs a live sampler.
		return heartbeat - start >= MaximumSeconds * Stopwatch.Frequency ? "limit" : null;
	}

	internal void AfterFreeze()
	{
		_start = -1;
		_slow = 0;
		_healthy = 0;
	}
}
