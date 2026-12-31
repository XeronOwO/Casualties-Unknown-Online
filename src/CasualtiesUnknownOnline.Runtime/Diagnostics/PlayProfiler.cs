using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>
/// A single background writer. The only Unity-side signal is a monotonic timestamp.
/// Never call Unity, a mod, the console or a game logger from the sampler.
/// </summary>
internal sealed class PlayProfiler : IDisposable
{
	internal const int SampleIntervalMs = 50;
	private const int HistorySize = 50;
	private readonly string _directory;
	private readonly string _build;
	private readonly int _mainId = Thread.CurrentThread.ManagedThreadId;
	private readonly Func<Dictionary<Thread, StackTrace>>? _capture;
	private readonly AutoResetEvent _wake = new(false);
	private readonly ConcurrentQueue<ProfileNotice> _notices = new();
	private readonly ProfileTrigger _trigger = new();
	private readonly Queue<ProfileMetrics> _history = new(HistorySize);
	private volatile Thread? _worker;
	private volatile bool _shutdown;
	private volatile int _threshold;
	private volatile SessionRole _role;
	private volatile ProfileSegment? _active;
	private long _heartbeat;
	private int _manual;
	private int _request;
	private uint _nativeId;

	internal PlayProfiler(string directory, string build, Func<Dictionary<Thread, StackTrace>>? capture = null)
	{
		_directory = directory;
		_build = build;
		_capture = capture;
	}

	internal ProfileSegment? Active => _active;
	internal Action<ProfileSegment>? OnStall { get; set; }
	internal bool IsManual => Volatile.Read(ref _manual) != 0;
	internal bool TryRead(out ProfileNotice notice) => _notices.TryDequeue(out notice);

	internal void Heartbeat(SessionRole role)
	{
		_role = role;
		if (_shutdown || (_threshold == 0 && !IsManual))
		{
			return;
		}
		Volatile.Write(ref _heartbeat, Stopwatch.GetTimestamp());
		if (_active is { } segment)
		{
			segment.Stalled = false;
			if (!segment.Manual)
			{
				_wake.Set();
			}
		}
	}

	internal void Arm(int threshold)
	{
		if (_threshold == 0 && threshold > 0 && !IsManual)
		{
			Volatile.Write(ref _heartbeat, Stopwatch.GetTimestamp());
		}
		_threshold = threshold;
		Apply();
	}

	internal void Manual(bool start)
	{
		if (start && _threshold == 0)
		{
			Volatile.Write(ref _heartbeat, Stopwatch.GetTimestamp());
		}
		Volatile.Write(ref _manual, start ? ++_request : 0);
		Apply();
	}

	// May be called by a notification for an older capture.
	internal void Stop(ProfileSegment segment)
	{
		if (_active == segment && !_shutdown)
		{
			segment.StopRequested = true;
			Interlocked.CompareExchange(ref _manual, 0, segment.Request);
			try
			{
				_wake.Set();
			}
			catch (ObjectDisposedException) when (_shutdown)
			{
				// A shell click finished concurrently with game shutdown.
			}
		}
	}

	private void Apply()
	{
		if (_shutdown)
		{
			return;
		}
		if (_worker is null && (_threshold > 0 || IsManual))
		{
			try
			{
				_nativeId = ProfileMeter.GetCurrentThreadId();
				Volatile.Write(ref _heartbeat, Stopwatch.GetTimestamp());
				_worker = new Thread(Watch) { IsBackground = true, Name = "CUO profile watchdog" };
				_worker.Start();
				return;
			}
			catch (Exception ex)
			{
				_worker = null;
				Fail(ex);
				return;
			}
		}
		_wake.Set();
	}

	private void Watch()
	{
		while (!_shutdown)
		{
			if (_threshold == 0 && !IsManual)
			{
				_wake.WaitOne();
				continue;
			}
			try
			{
				using var meter = new ProfileMeter(_nativeId);
				MonitorGame(meter, _capture ?? BindMono());
			}
			catch (Exception ex)
			{
				Fail(ex);
			}
			finally
			{
				_history.Clear();
				_active = null;
			}
		}
	}

	private void Fail(Exception ex)
	{
		_threshold = 0;
		Volatile.Write(ref _manual, 0);
		_notices.Enqueue(new ProfileNotice(_active, "failed-" + ex.GetType().Name));
	}

	private static Func<Dictionary<Thread, StackTrace>> BindMono()
	{
		// The player's mscorlib supplies its own cross-thread unwinder. The public
		// StackTrace(Thread, bool) constructor only accepts the calling thread there.
		var method = typeof(Thread).GetMethod("Mono_GetStackTraces", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
			?? throw new PlatformNotSupportedException("Missing Mono thread sampler.");
		return (Func<Dictionary<Thread, StackTrace>>)method.CreateDelegate(typeof(Func<Dictionary<Thread, StackTrace>>));
	}

	private void MonitorGame(ProfileMeter meter, Func<Dictionary<Thread, StackTrace>> capture)
	{
		var nextCounter = 0L;
		while (!_shutdown && (_threshold > 0 || IsManual))
		{
			var request = Volatile.Read(ref _manual);
			var threshold = _threshold;
			var beat = Volatile.Read(ref _heartbeat);
			var now = Stopwatch.GetTimestamp();
			var deadline = threshold * Stopwatch.Frequency / 1000;
			if (request != 0 || _trigger.Automatic(beat, now, deadline))
			{
				Record(meter, capture, request, request != 0 ? 0 : threshold, beat);
				nextCounter = 0;
				continue;
			}

			if (now >= nextCounter)
			{
				if (_history.Count == HistorySize)
				{
					_history.Dequeue();
				}
				_history.Enqueue(meter.Read(now, beat));
				nextCounter = now + Stopwatch.Frequency / 10;
			}
			var until = beat + deadline - now;
			WaitUntil(until > 0 ? Math.Min(beat + deadline, nextCounter) : nextCounter);
		}
	}

	private static void CheckSpace(DriveInfo volume)
	{
		if (volume.AvailableFreeSpace < 128L * 1024 * 1024)
		{
			throw new IOException("Low disk space.");
		}
	}

	private void Record(ProfileMeter meter, Func<Dictionary<Thread, StackTrace>> capture, int request, int threshold, long beat)
	{
		var manual = request != 0;
		var start = Stopwatch.GetTimestamp();
		var initial = meter.Read(start, beat);
		// Take the first sample before paying for directory creation and serializer warmup.
		var beforeFirst = Stopwatch.GetTimestamp();
		var first = capture();
		var cost = Elapsed(beforeFirst);
		Directory.CreateDirectory(_directory);
		var volume = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(_directory))!);
		CheckSpace(volume);
		var name = $"cuo-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{(manual ? "manual" : "stall")}-{Guid.NewGuid().ToString("N").Substring(0, 8)}.pftrace";
		var segment = new ProfileSegment(name, request, threshold) { InitialGapMs = initial.Gap };
		_active = segment;
		using var file = new FileStream(Path.Combine(_directory, name), FileMode.CreateNew, FileAccess.Write, FileShare.Read);
		var trace = new PerfettoProfile(file, !manual && _history.Count != 0 ? _history.Peek().Time : start,
			_mainId, _build, _role, threshold);
		if (!manual)
		{
			foreach (var sample in _history)
			{
				trace.Observe(sample);
			}
		}
		_history.Clear();
		trace.Mark(start, manual ? "Manual start" : $"Stall detected at {initial.Gap:F0} ms");
		Append(initial, first, cost);
		_notices.Enqueue(new ProfileNotice(segment, "start"));

		while (!_shutdown && !segment.StopRequested && request == Volatile.Read(ref _manual)
			&& (manual || (_threshold != 0 && beat == Volatile.Read(ref _heartbeat))))
		{
			if (_wake.WaitOne(SampleIntervalMs))
			{
				continue;
			}
			var current = Volatile.Read(ref _heartbeat);
			if (!manual && current != beat)
			{
				break;
			}
			if (segment.Samples % 64 == 0)
			{
				CheckSpace(volume);
			}
			var sample = meter.Read(Stopwatch.GetTimestamp(), current);
			var before = Stopwatch.GetTimestamp();
			var stacks = capture();
			Append(sample, stacks, Elapsed(before));
		}

		// Stopping a capture cannot start another one for the very same stall.
		if (!manual || segment.Stalled)
		{
			_trigger.Suppress(manual ? Volatile.Read(ref _heartbeat) : beat);
		}
		segment.Stalled = false;
		var reason = _shutdown ? "shutdown" : segment.StopRequested || manual ? "stopped" : _threshold == 0 ? "disabled" : "recovered";
		var end = Stopwatch.GetTimestamp();
		trace.Observe(meter.Read(end, Volatile.Read(ref _heartbeat)));
		trace.Mark(end, reason);
		trace.Dispose();
		_active = null;
		_notices.Enqueue(new ProfileNotice(segment, reason));

		void Append(ProfileMetrics metrics, Dictionary<Thread, StackTrace> stacks, double elapsed)
		{
			trace.Observe(metrics, stacks, elapsed);
			segment.TotalCostMs += elapsed;
			segment.PeakCostMs = Math.Max(elapsed, segment.PeakCostMs);
			segment.Samples++;
			// Brief hitches resolve before a player could act on a shell notice.
			var stalled = metrics.Gap >= 1500 && metrics.Gap >= threshold;
			if (stalled && !segment.Stalled && Volatile.Read(ref _heartbeat) <= metrics.Time - Stopwatch.Frequency)
			{
				segment.Stalled = true;
				OnStall?.Invoke(segment);
			}
			else if (!stalled)
			{
				segment.Stalled = false;
			}
		}
	}

	private static double Elapsed(long start) => (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;

	private void WaitUntil(long target)
	{
		var remaining = (target - Stopwatch.GetTimestamp()) * 1000d / Stopwatch.Frequency;
		if (remaining > 0)
		{
			_wake.WaitOne((int)Math.Ceiling(remaining));
		}
	}

	public void Dispose()
	{
		if (_shutdown)
		{
			return;
		}
		_shutdown = true;
		_wake.Set();
		if (_worker is null || _worker.Join(500))
		{
			_wake.Dispose();
		}
	}
}
