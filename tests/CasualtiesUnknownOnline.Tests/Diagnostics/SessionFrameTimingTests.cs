using System.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Diagnostics;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Diagnostics;

public sealed class SessionFrameTimingTests
{
	private static long At(int ms) => Stopwatch.Frequency * ms / 1000;

	[Fact]
	public void RepeatedFixedStepsPartitionTheGapWithoutCountingDispatchTwice()
	{
		var timing = new SessionFrameTiming();
		timing.Begin(SessionRole.Host, At(100), 0);
		timing.Record(NetMsg.SpeechMsg, At(3));
		timing.End(At(110));
		timing.EndLateUpdate(At(116));
		timing.BeginFixedUpdate(At(131));
		timing.BeginFixedUpdate(At(170));
		timing.BeginFixedUpdate(At(306));
		var gap = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Host, At(320), 0));
		Assert.Equal(3, gap.FixedSteps);
		Assert.Equal(6, gap.ToLateEndMs);
		Assert.Equal(15, gap.AfterLateMs);
		Assert.Equal(175, gap.FixedSpanMs);
		Assert.Equal(14, gap.AfterFixedMs);
		Assert.Equal(gap.GapMs, gap.UpdateMs + gap.ToLateEndMs + gap.AfterLateMs + gap.FixedSpanMs + gap.AfterFixedMs);
	}

	[Fact]
	public void NoFixedStepLeavesTheWholeTailAfterLateUpdateAndClearsThePreviousStep()
	{
		var timing = new SessionFrameTiming();
		timing.Begin(SessionRole.Guest, At(1), 0);
		timing.End(At(3));
		timing.EndLateUpdate(At(8));
		timing.BeginFixedUpdate(At(10));
		var single = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Guest, At(101), 0));
		Assert.Equal(1, single.FixedSteps);
		Assert.Equal(0, single.FixedSpanMs);
		Assert.Equal(91, single.AfterFixedMs);
		timing.End(At(104));
		timing.EndLateUpdate(At(105));
		var paused = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Guest, At(401), 0));
		Assert.Equal(1, paused.ToLateEndMs);
		Assert.Equal(296, paused.AfterLateMs);
		Assert.Equal(0, paused.FixedSteps);
		Assert.Null(paused.FixedSpanMs);
		Assert.Null(paused.AfterFixedMs);
	}

	[Fact]
	public void MissingLateUpdateAndRoleChangesCannotRecyclePreviousBoundaries()
	{
		var timing = new SessionFrameTiming();
		timing.Begin(SessionRole.Host, At(0), 0);
		timing.End(At(3));
		timing.EndLateUpdate(At(4));
		timing.BeginFixedUpdate(At(10));
		Assert.Null(timing.Begin(SessionRole.Guest, At(500), 0));
		timing.End(At(501));
		timing.BeginFixedUpdate(At(540));
		var gap = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Guest, At(630), 0));
		Assert.Null(gap.ToLateEndMs);
		Assert.Null(gap.AfterLateMs);
		Assert.Equal(1, gap.FixedSteps);
		Assert.Equal(90, gap.AfterFixedMs);
	}

	[Fact]
	public void AGapReportsThePreviousUpdateAndItsSlowestMessageOnce()
	{
		var timing = new SessionFrameTiming();
		Assert.Null(timing.Begin(SessionRole.Guest, At(1), 2));
		timing.Record(NetMsg.EntitySpawned, At(16));
		timing.Record(NetMsg.SpeechMsg, At(10));
		timing.Record(NetMsg.SpeechMsg, At(8));
		timing.End(At(40));
		var stall = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Guest, At(213), 3));
		Assert.Equal(212, stall.GapMs, 2);
		Assert.Equal(39, stall.UpdateMs, 2);
		Assert.Equal(34, stall.PacketMs, 2);
		Assert.Equal(3, stall.Messages);
		Assert.Equal(NetMsg.SpeechMsg, stall.Heaviest);
		Assert.Equal(18, stall.GroupMs, 2);
		Assert.Equal(16, stall.LongestMs, 2);
		Assert.Equal(NetMsg.EntitySpawned, stall.Longest);
		Assert.Equal(1, stall.Collections);
		timing.End(At(214));
		Assert.Null(timing.Begin(SessionRole.Guest, At(229), 3));
	}

	[Fact]
	public void ReportsEachQualifyingGapAndResetsOnLeavingTheWorld()
	{
		var timing = new SessionFrameTiming();
		Assert.Null(timing.Begin(SessionRole.Host, At(0), 7));
		timing.End(At(12));
		var first = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Host, At(200), 7));
		Assert.Equal(200, first.GapMs, 2);
		timing.End(At(210));
		var second = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Host, At(600), 7));
		Assert.Equal(400, second.GapMs, 2);
		timing.End(At(725));
		var third = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Host, At(900), 7));
		Assert.Equal(300, third.GapMs, 2);
		Assert.Null(third.Longest);
		timing.End(At(902));
		Assert.Null(timing.Begin(SessionRole.None, At(6300), 8));
		Assert.False(timing.Recording);
		Assert.Null(timing.Begin(SessionRole.Guest, At(7500), 11));
		timing.End(At(7512));
		var guestGap = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Guest, At(7670), 11));
		Assert.Equal(170, guestGap.GapMs, 2);
		timing.End(At(7671));
		Assert.Null(timing.Begin(SessionRole.Host, At(9000), 12));
	}
}
