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
	public void CoalescesBurstsAndResetsOnLeavingTheWorld()
	{
		var timing = new SessionFrameTiming();
		Assert.Null(timing.Begin(SessionRole.Host, At(0), 7));
		timing.End(At(12));
		Assert.Null(timing.Begin(SessionRole.Host, At(90), 7));
		timing.End(At(95));
		Assert.NotNull(timing.Begin(SessionRole.Host, At(200), 7));
		timing.End(At(210));
		Assert.Null(timing.Begin(SessionRole.Host, At(600), 7));
		timing.End(At(605));
		Assert.Null(timing.Begin(SessionRole.Host, At(720), 7));
		timing.End(At(725));
		for (var ms = 730; ms < 5200; ms += 10)
		{
			Assert.Null(timing.Begin(SessionRole.Host, At(ms), 7));
			timing.End(At(ms + 1));
		}
		var summary = Assert.IsType<SessionFrameTiming.Stall>(timing.Begin(SessionRole.Host, At(5200), 7));
		Assert.Equal(2, summary.Count);
		Assert.Equal(400, summary.GapMs, 2);
		Assert.Equal(At(600), summary.ObservedAt);
		Assert.Null(summary.Longest);
		timing.End(At(5202));
		Assert.Null(timing.Begin(SessionRole.None, At(6300), 8));
		Assert.False(timing.Recording);
		Assert.Null(timing.Begin(SessionRole.Guest, At(7500), 11));
		timing.End(At(7512));
		Assert.NotNull(timing.Begin(SessionRole.Guest, At(7670), 11));
		timing.End(At(7671));
		Assert.Null(timing.Begin(SessionRole.Host, At(9000), 12));
	}
}
