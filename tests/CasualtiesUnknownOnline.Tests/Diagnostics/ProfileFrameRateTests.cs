using System.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Diagnostics;

public sealed class ProfileFrameRateTests
{
	private static readonly long Second = Stopwatch.Frequency;
	private static readonly ProfileFrameContext World = new(true, false, true, 0, -1);

	[Theory]
	[InlineData(15, true)]
	[InlineData(23, true)]
	[InlineData(24, false)]
	[InlineData(30, false)]
	public void TheAbsoluteFloorDoesNotRequirePastHealthyPlay(int fps, bool shouldStart)
	{
		var rate = new ProfileFrameRate();
		Assert.Null(rate.Observe(0, 0));
		Assert.Null(rate.Observe(Second, fps));
		Assert.Null(rate.Observe(2 * Second, 2 * fps));
		var trigger = rate.Observe(3 * Second, 3 * fps);
		Assert.Equal(shouldStart, trigger.HasValue);
		if (shouldStart)
		{
			Assert.Equal(new ProfileSlowdown(fps, 0, 24, 50), trigger);
			Assert.True(trigger!.Value.BelowFloor);
		}
	}

	[Theory]
	[InlineData(120, 45, 50, true)]
	[InlineData(60, 30, 50, true)]
	[InlineData(60, 31, 50, false)]
	[InlineData(60, 36, 40, true)]
	[InlineData(60, 36, 0, false)]
	public void RelativeDropsUseTheLocalMedianAndIgnoreAnIsolatedHighOutlier(int normal, int slow, int percent, bool trigger)
	{
		var rate = new ProfileFrameRate(0, percent);
		var stream = new Updates(rate);
		stream.WithoutTrigger(normal, normal, normal * 3, normal);
		Assert.Equal(0, rate.Typical);
		stream.WithoutTrigger(normal);
		Assert.Equal(normal, rate.Typical);
		stream.WithoutTrigger(slow, slow);
		var result = stream.Next(slow);
		Assert.Equal(trigger, result.HasValue);
		if (trigger)
		{
			Assert.False(result!.Value.BelowFloor);
			Assert.Equal(normal, result.Value.Typical);
		}
	}

	[Fact]
	public void OneLongIntervalAndRepeatedPollsCannotStandInForSlowUpdates()
	{
		var rate = new ProfileFrameRate();
		rate.Observe(0, 0);
		for (var i = 0; i < 100; i++)
		{
			Assert.Null(rate.Observe(0, 0));
		}
		Assert.Null(rate.Observe(4 * Second, 1));
		Assert.Null(rate.Observe(5 * Second, 61));
		Assert.Null(rate.Observe(6 * Second, 76));
		Assert.Null(rate.Observe(7 * Second, 91));
		rate.AfterFreeze();
		Assert.Null(rate.Observe(20 * Second, 92));
		Assert.Null(rate.Observe(21 * Second, 107));
		Assert.False(rate.InEpisode);
	}

	[Fact]
	public void NormalInterruptionsResetTheSlowStreakAndRecoveryMustLastTwoWindows()
	{
		var rate = new ProfileFrameRate();
		var stream = new Updates(rate);
		stream.WithoutTrigger(60, 60, 60, 60, 60, 14, 14, 60, 14, 14);
		Assert.NotNull(stream.Next(14));
		Assert.True(rate.InEpisode);
		stream.WithoutTrigger(60, 14, 60);
		Assert.True(rate.InEpisode);
		Assert.Equal("recovered", rate.RecordingEnd(11 * Second, 15 * Second, stream.Frames + 60));
		Assert.False(rate.InEpisode);
	}

	[Fact]
	public void LongSlowPlaySavesOnceAndCannotTrainAwayTheDropOrRestartBeforeRecovery()
	{
		var rate = new ProfileFrameRate();
		var stream = new Updates(rate);
		stream.WithoutTrigger(120, 120, 120, 120, 120, 45, 45);
		Assert.NotNull(stream.Next(45));
		var start = 8 * Second;
		for (var elapsed = 1; elapsed <= 30; elapsed++)
		{
			var outcome = rate.RecordingEnd(start, start + elapsed * Second, stream.Frames + 45 * elapsed);
			Assert.Equal(elapsed < 30 ? null : "limit", outcome);
		}
		for (var i = 31; i <= 75; i++)
		{
			Assert.Null(rate.Observe(start + i * Second, stream.Frames + 45 * i));
		}
		Assert.True(rate.InEpisode);
		Assert.Equal(120, rate.Typical);
		var resumed = new Updates(rate, 83, stream.Frames + 45 * 75);
		resumed.WithoutTrigger(120, 120, 45, 45);
		Assert.NotNull(resumed.Next(45));
	}

	[Fact]
	public void AStoppedSegmentStaysSuppressedAcrossMoreSlowFramesAndAFurtherFreeze()
	{
		var rate = new ProfileFrameRate();
		var stream = new Updates(rate);
		stream.WithoutTrigger(12, 12);
		Assert.NotNull(stream.Next(12));
		stream.WithoutTrigger(12, 12, 12);
		rate.AfterFreeze();
		stream.WithoutTrigger(12, 12, 12, 12);
		Assert.True(rate.InEpisode);
		stream.WithoutTrigger(60, 60);
		Assert.False(rate.InEpisode);
		stream.WithoutTrigger(12, 12);
		Assert.NotNull(stream.Next(12));
	}

	[Fact]
	public void BackgroundAndLoadingSuspendFpsDetectionAndPacingChangesStartFresh()
	{
		Assert.Null((World with { Focused = false }).Monitor(24, 50));
		Assert.Null((World with { Loading = true }).Monitor(24, 50));
		var menu = (World with { InWorld = false }).Monitor(24, 50)!;
		new Updates(menu).WithoutTrigger(200, 200, 200, 200, 200);
		Assert.Equal(200, menu.Typical);
		var game = World.Monitor(24, 50)!;
		new Updates(game).WithoutTrigger(45, 45, 45, 45, 45);
		Assert.Equal(45, game.Typical);
		var capped = (World with { TargetFps = 15 }).Monitor(24, 50)!;
		var stream = new Updates(capped);
		stream.WithoutTrigger(15, 14, 15, 15, 15, 12, 12, 12, 11, 11);
		Assert.Equal(12, stream.Next(11)!.Value.Floor);
		Assert.Equal(0, (World with { TargetFps = 15, VSync = 1 }).Cap);
	}

	[Fact]
	public void BothRateTestsCanBeDisabledWithoutLosingManualRateCounters()
	{
		var rate = World.Monitor(0, 0)!;
		new Updates(rate).WithoutTrigger(120, 120, 120, 120, 120, 12, 12, 12);
		Assert.Equal(12, rate.Fps);
		Assert.False(rate.InEpisode);
	}

	[Fact]
	public void HistoryKeepsResourceReadingsButDoesNotMixRatesAcrossScenes()
	{
		var original = new ProfileMetrics(1000, 80, 30, 1234, 4567, 800, 2, 75, 15, 15);
		var menu = new ProfileFrameRate();
		Assert.Equal(original, original.ForContext(menu, menu));
		Assert.Equal(original with { Fps = -1, TypicalFps = 0 }, original.ForContext(menu, new ProfileFrameRate()));
		Assert.Equal(original with { Fps = -1, TypicalFps = 0 }, original.ForContext(menu, null));
	}

	[Fact]
	public void CountWrapAndUnevenObservationTimesUseRealElapsedTime()
	{
		var rate = new ProfileFrameRate();
		rate.Observe(0, int.MaxValue - 9);
		rate.Observe(Second / 2, int.MinValue + 10);
		Assert.Equal(-1, rate.Fps);
		rate.Observe(Second * 3 / 2, int.MinValue + 50);
		Assert.Equal(40, rate.Fps);
	}

	private sealed class Updates
	{
		private readonly ProfileFrameRate _rate;
		private long _time;
		internal int Frames { get; private set; }

		internal Updates(ProfileFrameRate rate, int seconds = 0, int frames = 0)
		{
			_rate = rate;
			_time = seconds * Second;
			Frames = frames;
			Assert.Null(rate.Observe(_time, Frames));
		}

		internal ProfileSlowdown? Next(int fps)
		{
			_time += Second;
			Frames += fps;
			return _rate.Observe(_time, Frames);
		}

		internal void WithoutTrigger(params int[] rates)
		{
			foreach (var rate in rates)
			{
				Assert.Null(Next(rate));
			}
		}
	}
}
