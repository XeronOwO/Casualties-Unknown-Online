using CasualtiesUnknownOnline.Runtime.Session.Items;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Items;

/// <summary>
/// The host's position-stream throttle (SettledStreamThrottle): a settled item
/// re-aligns at 1 Hz for every configured rate, except the
/// motion→rest edge which forces one immediate tick — the guest's copy stops
/// by itself but its final resting spot must converge on the authority's, and
/// waiting for the round would leave the end state open for up to a second.
/// </summary>
public class SettledStreamThrottleTests
{
	private const ulong Item = 42;
	private const ulong Other = 43;

	private long _now;

	private bool Pump(SettledStreamThrottle throttle, bool settled)
	{
		throttle.BeginPump(_now);
		_now += 100;
		return throttle.ShouldSend(Item, settled);
	}

	[Fact]
	public void MovingItem_AlwaysSent()
	{
		var throttle = new SettledStreamThrottle();

		for (var i = 0; i < 25; i++)
		{
			Assert.True(Pump(throttle, settled: false));
		}
	}

	[Fact]
	public void SettledEdge_SentImmediately()
	{
		var throttle = new SettledStreamThrottle();
		Pump(throttle, settled: false); // was moving

		Assert.True(Pump(throttle, settled: true), "the motion→rest edge forces one immediate tick");
	}

	[Fact]
	public void SettledContinuation_SkippedUntilRound()
	{
		var throttle = new SettledStreamThrottle();
		Pump(throttle, settled: false); // pump 1 — moving
		Pump(throttle, settled: true); // pump 2 — the edge, sent

		// Pumps 3..9: no edge, no round — skipped (the 10th pump rounds).
		for (var i = 0; i < 7; i++)
		{
			Assert.False(Pump(throttle, settled: true), $"pump {i + 3}: settled non-edge outside the round must not send");
		}
	}

	[Fact]
	public void SettledRound_SentOnceASecond()
	{
		var throttle = new SettledStreamThrottle();
		Pump(throttle, settled: false);
		Pump(throttle, settled: true); // the edge

		// Pumps 3..10: the 10th is the round (tick 10 % 10 == 0) — sent.
		for (var i = 0; i < 8; i++)
		{
			Assert.False(Pump(throttle, settled: true));
		}

		Assert.True(Pump(throttle, settled: true), "the 1 Hz round re-aligns a settled item");
		Assert.False(Pump(throttle, settled: true), "the following pump is not a round");
	}

	[Fact]
	public void MovingAgain_ResetsTheEdge()
	{
		var throttle = new SettledStreamThrottle();
		Pump(throttle, settled: false);
		Pump(throttle, settled: true); // the edge
		Pump(throttle, settled: true); // skipped

		Assert.True(Pump(throttle, settled: false), "a moving item always sends");
		Assert.True(Pump(throttle, settled: true), "settled again = a NEW edge — one immediate tick");
		Assert.False(Pump(throttle, settled: true), "then back to the round cadence");
	}

	[Fact]
	public void Items_Isolated()
	{
		var throttle = new SettledStreamThrottle();
		throttle.BeginPump(_now);
		_now += 100;
		Assert.True(throttle.ShouldSend(Item, settled: true), "A's edge");
		Assert.True(throttle.ShouldSend(Other, settled: true), "B's OWN edge (each item's first settled send)");
		throttle.BeginPump(_now);
		_now += 100;
		Assert.False(throttle.ShouldSend(Item, settled: true), "A settled, non-edge, non-round — skipped");
		Assert.True(throttle.ShouldSend(Other, settled: false), "B moving — sent");
	}

	[Fact]
	public void SingleSettledItem_EdgeThenRoundCadence()
	{
		// A lone settled item (no moving preamble): edge → skipped until one second.
		var throttle = new SettledStreamThrottle();
		Assert.True(Pump(throttle, settled: true), "first pump = the edge, sent");
		for (var i = 0; i < 9; i++)
		{
			Assert.False(Pump(throttle, settled: true));
		}

		Assert.True(Pump(throttle, settled: true), "one second starts the round");
	}

	[Fact]
	public void Round_IsSharedByItemsAndIndependentOfMotionFrequency()
	{
		var throttle = new SettledStreamThrottle();
		for (var ms = 0; ms < 1000; ms += 16)
		{
			throttle.BeginPump(ms);
			Assert.Equal(ms == 0, throttle.ShouldSend(Item, settled: true));
			Assert.Equal(ms == 0, throttle.ShouldSend(Other, settled: true));
		}

		throttle.BeginPump(1008);
		Assert.True(throttle.ShouldSend(Item, settled: true));
		Assert.True(throttle.ShouldSend(Other, settled: true));
	}
}
