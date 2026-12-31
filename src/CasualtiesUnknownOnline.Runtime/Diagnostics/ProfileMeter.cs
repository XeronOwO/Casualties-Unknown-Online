using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CasualtiesUnknownOnline.Runtime.Diagnostics;

/// <summary>Query the current game and its main thread without posting work to Unity.</summary>
internal sealed class ProfileMeter : IDisposable
{
	private const int QueryLimitedInformation = 0x0800;
	private static readonly IntPtr Process = new(-1);
	private readonly SafeWaitHandle _main;
	private long _lastTime;
	private long _lastProcess;
	private long _lastMain;

	internal ProfileMeter(uint mainThread)
	{
		_main = OpenThread(QueryLimitedInformation, false, mainThread);
		if (_main.IsInvalid)
		{
			_main.Dispose();
			throw new InvalidOperationException("Main thread counters unavailable.");
		}
	}

	internal ProfileMetrics Read(long now, long heartbeat)
	{
		if (!GetProcessTimes(Process, out _, out _, out var kernel, out var user)
			|| !GetThreadTimes(_main, out _, out _, out var mainKernel, out var mainUser)
			|| !K32GetProcessMemoryInfo(Process, out var memory, Marshal.SizeOf<MemoryCounters>()))
		{
			throw new InvalidOperationException("Game counters unavailable.");
		}

		var process = kernel + user;
		var main = mainKernel + mainUser;
		var elapsed = _lastTime == 0 ? 0 : (now - _lastTime) * (1d * TimeSpan.TicksPerSecond / Stopwatch.Frequency);
		var reading = new ProfileMetrics(now, elapsed > 0 ? (process - _lastProcess) * 100d / elapsed : 0,
			elapsed > 0 ? (main - _lastMain) * 100d / elapsed : 0, memory.WorkingSet, memory.Private,
			GC.GetTotalMemory(false), GC.CollectionCount(0), (now - heartbeat) * 1000d / Stopwatch.Frequency);
		_lastTime = now;
		_lastProcess = process;
		_lastMain = main;
		return reading;
	}

	public void Dispose() => _main.Dispose();

	// PROCESS_MEMORY_COUNTERS_EX on the x64 player.
	[StructLayout(LayoutKind.Explicit, Size = 80)]
	private struct MemoryCounters
	{
		[FieldOffset(16)] internal long WorkingSet;
		[FieldOffset(72)] internal long Private;
	}

	[DllImport("kernel32.dll")]
	internal static extern uint GetCurrentThreadId();

	[DllImport("kernel32.dll")]
	private static extern SafeWaitHandle OpenThread(int access, bool inherit, uint id);

	[DllImport("kernel32.dll")]
	private static extern bool GetThreadTimes(SafeWaitHandle thread, out long start, out long end, out long kernel, out long user);

	[DllImport("kernel32.dll")]
	private static extern bool GetProcessTimes(IntPtr process, out long start, out long end, out long kernel, out long user);

	[DllImport("kernel32.dll")]
	private static extern bool K32GetProcessMemoryInfo(IntPtr process, out MemoryCounters counters, int bytes);
}
