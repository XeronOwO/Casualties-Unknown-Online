using System;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session.AdaptiveSync;

public sealed class PeriodicSendScheduleTests
{
	[Fact]
	public void AStalledFractionalClockSkipsAllMissedDeadlines()
	{
		var schedule = new PeriodicSendSchedule();
		schedule.ScheduleFrequency(0, 60);
		Assert.False(schedule.IsDue(16));
		Assert.True(schedule.IsDue(17));
		schedule.ScheduleFrequency(17, 60);
		Assert.False(schedule.IsDue(33));
		schedule.ScheduleFrequency(1040, 60);
		Assert.False(schedule.IsDue(1041));
		Assert.True(schedule.IsDue(1050));
		schedule.Reset();
		Assert.True(schedule.IsDue(0));
	}

	[Theory]
	[InlineData(1)]
	[InlineData(10)]
	[InlineData(20)]
	[InlineData(30)]
	[InlineData(59)]
	[InlineData(60)]
	public void FractionalPeriodsNeitherDriftNorExceedTheCeiling(int hz)
	{
		var schedule = new PeriodicSendSchedule();
		var sent = 0;
		for (long ms = 0; ms < 10000; ms++)
		{
			var now = int.MaxValue - 100 + ms;
			if (schedule.IsDue(now))
			{
				schedule.ScheduleFrequency(now, hz);
				Assert.False(schedule.IsDue(now));
				sent++;
			}
		}

		Assert.Equal(10 * hz, sent);
	}

	[Fact]
	public void FirstActiveUpdateSendsImmediately()
	{
		var schedule = new PeriodicSendSchedule();

		Assert.True(schedule.IsDue(10_000));
		schedule.ScheduleNext(10_000, 50);
		Assert.False(schedule.IsDue(10_049));
		Assert.True(schedule.IsDue(10_050));
		schedule.ScheduleNext(10_050, 50);
	}

	[Fact]
	public void FrameQuantizationDoesNotAccumulateCadenceDrift()
	{
		var schedule = new PeriodicSendSchedule();
		var sends = 0;
		for (var now = 0; now <= 1_008; now += 16)
		{
			if (schedule.IsDue(now))
			{
				schedule.ScheduleNext(now, 50);
				sends++;
			}
		}

		Assert.Equal(21, sends);
	}

	[Fact]
	public void LongFrameStallSkipsMissedPeriodsWithoutCatchUpBurst()
	{
		var schedule = new PeriodicSendSchedule();
		Assert.True(schedule.IsDue(100));
		schedule.ScheduleNext(100, 50);

		Assert.True(schedule.IsDue(430));
		schedule.ScheduleNext(430, 50);
		Assert.False(schedule.IsDue(431));
		Assert.True(schedule.IsDue(450));
	}

	[Fact]
	public void TickCountWrapDoesNotPauseTheSchedule()
	{
		var schedule = new PeriodicSendSchedule();
		var beforeWrap = (long)int.MaxValue - 20;
		Assert.True(schedule.IsDue(beforeWrap));
		schedule.ScheduleNext(beforeWrap, 50);
		Assert.False(schedule.IsDue((long)int.MaxValue - 10));
		Assert.True(schedule.IsDue((long)int.MinValue + 30));
	}

	[Fact]
	public void NonPositiveIntervalIsRejected()
	{
		var schedule = new PeriodicSendSchedule();
		Assert.Throws<ArgumentOutOfRangeException>(() => schedule.ScheduleNext(0, 0));
	}
}
