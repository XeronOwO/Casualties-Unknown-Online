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
