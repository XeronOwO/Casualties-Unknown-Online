using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Session;
using ProtoBuf;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Diagnostics;

public sealed class PlayProfileTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void LoadingRecordsCountersWithoutCallingTheNativeUnwinder(bool manual)
	{
		var directory = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		var window = new ProfileStackWindow();
		var calls = 0;
		using var recorder = new PlayProfiler(directory, "test", () =>
		{
			Interlocked.Increment(ref calls);
			return ReadStacks();
		}, window);
		if (manual)
		{
			recorder.Manual(true);
		}
		else
		{
			recorder.Arm(100);
		}
		WaitFor(() => recorder.Active?.Samples >= 2);
		var segment = recorder.Active!;
		Assert.Equal(0, Volatile.Read(ref calls));
		window.ObserveFrame(true);
		window.ObserveFrame(true);
		WaitFor(() => Volatile.Read(ref calls) > 0);
		window.Pause();
		var samples = segment.Samples;
		var last = Volatile.Read(ref calls);
		window.ObserveFrame(true);
		window.ObserveFrame(false);
		WaitFor(() => segment.Samples >= samples + 3);
		Assert.Equal(last, Volatile.Read(ref calls));
		recorder.Stop(segment);
		WaitFor(() => recorder.Active == null);
		var trace = ReadPrefix(File.ReadAllBytes(Path.Combine(directory, segment.Name)));
		var markers = trace.Where(p => p.Event?.Kind == 3).Select(p => p.Event!.Name).ToList();
		Assert.Equal(2, markers.Count(name => name == "Loading - counters only"));
		Assert.Contains("Managed stack sampling resumed", markers);
		Assert.True(trace.Count(p => p.Event?.Track == 16) >= 5);
	}

	[Fact]
	public void FrameReferencesUsePerfettosUnpackedWireFormat()
	{
		using var stream = new MemoryStream();
		Serializer.Serialize(stream, new ProfilePacket.Callstack { Id = 1, Frames = [1, 2, 3] });
		Assert.Equal(new byte[] { 8, 1, 16, 1, 16, 2, 16, 3 }, stream.ToArray());
	}

	[Fact]
	public void NewInstallsMonitorLongStallsWithoutRecordingShortHitches()
	{
		Assert.True(ProfileTrigger.EnabledByDefault);
		Assert.Equal(10000, ProfileTrigger.Threshold(true, 2000, loading: true));
		Assert.Equal(2000, ProfileTrigger.Threshold(true, 2000, loading: false));
		Assert.Equal(3500, ProfileTrigger.Threshold(true, 3500, loading: false));
		Assert.Equal(0, ProfileTrigger.Threshold(false, 2000, loading: true));
		Assert.Equal(0, ProfileTrigger.Threshold(false, 2000, loading: false));
		var policy = new ProfileTrigger();
		Assert.False(policy.Automatic(0, 500, ProfileTrigger.DefaultThresholdMs));
		Assert.False(policy.Automatic(0, 1999, ProfileTrigger.DefaultThresholdMs));
		Assert.True(policy.Automatic(0, 2000, ProfileTrigger.DefaultThresholdMs));
		Assert.False(policy.Automatic(1700, 2500, ProfileTrigger.DefaultThresholdMs));
	}

	[Fact]
	public void NoHeartbeatIsNeededToStartOrStopAStalledCapture()
	{
		var policy = new ProfileTrigger();
		Assert.False(policy.Automatic(100, 599, 500));
		Assert.True(policy.Automatic(100, 600, 500));
		Assert.True(policy.Automatic(100, 3000, 500));
		policy.Suppress(100);
		Assert.False(policy.Automatic(100, 9000, 500));
		Assert.False(policy.Automatic(9100, 9101, 500));
		Assert.True(policy.Automatic(9100, 9600, 500));
		Assert.False(policy.Automatic(9100, 19600, 0));
	}

	[Fact]
	public void ACompleteSampleIsReadableBeforeDisposeAndSurvivesATornTail()
	{
		using var output = new MemoryStream();
		var sample = ReadStacks();
		var stamp = Stopwatch.GetTimestamp();
		using var trace = new PerfettoProfile(output, stamp, Thread.CurrentThread.ManagedThreadId, "test-build", SessionRole.Guest, 500);
		trace.Observe(new ProfileMetrics(stamp, 120, 0, 4096, 8192, 2048, 2, 512), sample, 0.6);
		var prefix = output.ToArray();
		trace.Observe(new ProfileMetrics(stamp + Stopwatch.Frequency, 25, 10, 8192, 12288, 3072, 3, 0), sample, 0.5);
		var bytes = output.ToArray();
		Assert.True(bytes.Length > prefix.Length);
		Assert.Equal(prefix, bytes[..prefix.Length]);
		var packets = ReadPrefix(bytes[..^1]);
		Assert.Contains(packets, p => p.Stack is not null);
		Assert.Contains(packets, p => p.Event?.Value == 0);
		Assert.Contains(packets, p => p.Event?.Value == 8192);
		Assert.Contains(packets, p => p.Track?.Thread?.Name == "Main");
		var text = Encoding.UTF8.GetString(prefix);
		Assert.Contains(nameof(PlayProfileTests), text);
		Assert.DoesNotContain(nameof(ACompleteSampleIsReadableBeforeDisposeAndSurvivesATornTail) + "(", text);
		Assert.Contains("test-build", text);
		Assert.DoesNotContain(TestScratch.Root, text);
		Assert.DoesNotContain("PlayProfileTests.cs", text);
		var complete = ReadPrefix(bytes);
		Assert.Single(complete, p => p.Interned?.Stacks?.Length > 0);
		Assert.Equal(ReadPrefix(prefix).Count(p => p.Interned?.Frames?.Length > 0),
			complete.Count(p => p.Interned?.Frames?.Length > 0));
		Assert.Equal(2, complete.Count(p => p.Stack != null));
	}

	[Fact]
	public void ManualCaptureStopsWithoutWaitingForAnUpdateAndDoesNotPersist()
	{
		var directory = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		using var recorder = new PlayProfiler(directory, "test", ReadStacks);
		recorder.Heartbeat(SessionRole.Host);
		Assert.False(Directory.Exists(directory));
		recorder.Manual(true);
		WaitFor(() => recorder.Active?.Samples >= 2);
		var segment = recorder.Active!;
		recorder.Stop(segment);
		WaitFor(() => recorder.Active is null);
		Assert.False(recorder.IsManual);
		Assert.True(File.Exists(Path.Combine(directory, segment.Name)));
		recorder.Manual(true);
		WaitFor(() => recorder.Active?.Samples >= 1);
		recorder.Manual(false);
		WaitFor(() => recorder.Active is null);
		Assert.Equal(2, Directory.GetFiles(directory, "*.pftrace").Length);
	}

	[Fact]
	public void ContinuousSlowUpdatesProduceOneProfileThatClosesAfterRecovery()
	{
		var directory = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		using var recorder = new PlayProfiler(directory, "test", ReadStacks);
		recorder.Arm(ProfileTrigger.DefaultThresholdMs);
		// Simulate a slow mod on a live game loop. No individual frame exceeds the freeze threshold.
		PumpUntil(70, () => recorder.Active?.Samples >= 2);
		var segment = recorder.Active!;
		Assert.Contains("-fps-", segment.Name);
		PumpUntil(10, () => recorder.Active is null);
		recorder.Arm(0);
		var data = File.ReadAllBytes(Assert.Single(Directory.GetFiles(directory, "*.pftrace")));
		var text = Encoding.UTF8.GetString(data);
		Assert.Contains("Update rate", text);
		Assert.Contains("Slow updates", text);
		Assert.Contains("recovered", text);

		void PumpUntil(int interval, Func<bool> done)
		{
			var timer = Stopwatch.StartNew();
			using var tick = new AutoResetEvent(false);
			while (!done() && timer.ElapsedMilliseconds < 6000)
			{
				recorder.Heartbeat(SessionRole.Guest);
				tick.WaitOne(interval);
			}
			Assert.True(done(), $"The recorder did not react to updates every {interval} ms.");
		}
	}

	[Fact]
	public void ANewHeartbeatEndsOneStallAndRearmsForAnother()
	{
		var directory = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		using var recorder = new PlayProfiler(directory, "test", ReadStacks);
		recorder.Arm(100);
		recorder.Heartbeat(SessionRole.Guest);
		WaitFor(() => recorder.Active?.Samples >= 1);
		var first = recorder.Active!;
		recorder.Heartbeat(SessionRole.Guest);
		WaitFor(() => recorder.Active != first);
		WaitFor(() => recorder.Active?.Samples >= 1);
		Assert.NotEqual(first.Name, recorder.Active!.Name);
		recorder.Stop(first);
		Assert.NotNull(recorder.Active);
		recorder.Arm(0);
		WaitFor(() => recorder.Active is null);
		Assert.Equal(2, Directory.GetFiles(directory, "*.pftrace").Length);
	}

	[Fact]
	public void LongStallStopWorksWithoutAFrameAndDoesNotRetriggerUntilRecovery()
	{
		var directory = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		using var recorder = new PlayProfiler(directory, "test", ReadStacks);
		var count = 0;
		recorder.OnStall = segment =>
		{
			Interlocked.Increment(ref count);
			recorder.Stop(segment);
		};
		recorder.Arm(100);
		WaitFor(() => count != 0 && recorder.Active is null);
		Assert.Equal(1, count);
		Assert.True(recorder.TryRead(out var first));
		Assert.Equal("start", first.Reason);
		Assert.True(recorder.TryRead(out var stopped));
		Assert.Equal("stopped", stopped.Reason);
		Assert.Same(first.Segment, stopped.Segment);
		Assert.True(stopped.Segment!.Samples > 1);
		recorder.Heartbeat(SessionRole.Host);
		WaitFor(() => recorder.Active?.Samples >= 1);
		Assert.NotSame(stopped.Segment, recorder.Active);
		recorder.Arm(0);
	}

	[Fact]
	public void WriterFailureDisarmsWithoutReplacingAnExistingFileAndAllowsRetry()
	{
		var path = Path.Combine(TestScratch.Root, Guid.NewGuid().ToString("N"));
		File.WriteAllText(path, "existing");
		using var recorder = new PlayProfiler(path, "test", ReadStacks);
		recorder.Manual(true);
		ProfileNotice notice = default;
		WaitFor(() => recorder.TryRead(out notice));
		Assert.StartsWith("failed-", notice.Reason);
		Assert.False(recorder.IsManual);
		Assert.Null(recorder.Active);
		Assert.Equal("existing", File.ReadAllText(path));
		File.Delete(path);
		recorder.Manual(true);
		WaitFor(() => recorder.Active?.Samples > 0);
		recorder.Dispose();
		Assert.True(recorder.TryRead(out var start));
		Assert.Equal("start", start.Reason);
		Assert.True(recorder.TryRead(out var end));
		Assert.Equal("shutdown", end.Reason);
		Assert.Contains("shutdown", Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(path, end.Segment!.Name))));
	}

	private static Dictionary<Thread, StackTrace> ReadStacks() => new()
	{
		[Thread.CurrentThread] = new StackTrace(true),
	};

	private static List<ProfilePacket> ReadPrefix(byte[] data)
	{
		using var source = new MemoryStream(data);
		var result = new List<ProfilePacket>();
		while (source.Position < source.Length)
		{
			Assert.Equal(10, source.ReadByte());
			if (!Serializer.TryReadLengthPrefix(source, PrefixStyle.Base128, out var length) || source.Length - source.Position < length)
			{
				break;
			}
			result.Add(Serializer.Deserialize<ProfilePacket>(source, length: length));
		}
		return result;
	}

	private static void WaitFor(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(6)));
}
