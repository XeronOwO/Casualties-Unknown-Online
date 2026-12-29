using CasualtiesCraft;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class ArrowPassageTests
{
	[Theory]
	[InlineData(12, 0, 88)]
	[InlineData(-12, 0, 112)]
	[InlineData(0, 0, 100)]
	[InlineData(20, 60, 100)]
	public void TheBodyVelocityAtContactHasTheSameEffectOnEitherPeer(float vx, float vy, float expected)
	{
		var flight = new ArrowPassage();
		flight.Track(2, 11, 0, new ArrowPassage.Segment(10, 0, 12, 0, 100, 0), 100);
		Assert.False(flight.Report(2, 4, 11, 0, 102, float.NaN, 0));
		Assert.False(flight.Report(2, 4, 11, 0, 103, 0, float.PositiveInfinity));
		Assert.False(flight.Report(2, 4, 11, 0, 104, 1000, 1000));
		Assert.True(flight.Report(2, 4, 11, 0, 145, vx, vy));
		Assert.True(flight.Ready(150, out var hit));
		Assert.Equal(expected, Archery.RelativeSpeed(100, 0, vx, vy));
		Assert.Equal(expected, hit.RelativeSpeed);
		Assert.Equal(100f, hit.Vx);
	}

	[Fact]
	public void AClosePassIsNeverContactAndCannotRetrospectivelyHitAfterTheDeadline()
	{
		var flight = new ArrowPassage();
		flight.Track(2, 11, 0, new ArrowPassage.Segment(10, 0, 12, 0, 100, 0), 100);
		Assert.False(flight.Ready(220, out _));
		Assert.False(flight.Empty);
		Assert.True(flight.Ready(100 + ArrowPassage.Window + 1, out var miss));
		Assert.True(flight.Empty);
		Assert.Equal(0UL, miss.Player);
		Assert.False(flight.Report(2, 4, 11, 0, 100 + ArrowPassage.Window + 2));
	}

	[Fact]
	public void AConfirmedCrossingKeepsTheOriginalLimbWithoutWaitingForEveryOtherPlayer()
	{
		var flight = new ArrowPassage();
		flight.Track(2, 11, 0, new ArrowPassage.Segment(10, 0, 12, 0, 100, 0), 100);
		flight.Track(3, 15, 0, new ArrowPassage.Segment(12, 0, 14, 0, 98, 0), 120);
		Assert.True(flight.Report(2, 4, 11, 0.1f, 145));
		Assert.False(flight.Report(2, 1, 10.5f, 0, 150));
		Assert.True(flight.Ready(150, out var hit));
		Assert.Equal(2UL, hit.Player);
		Assert.Equal(4, hit.Limb);
		Assert.Equal(11, hit.X);
		Assert.Equal(0, hit.Y);
		Assert.Equal(100, hit.Vx);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void TheFirstActualContactWinsEvenWhenTheFartherTargetRespondsFirst(bool dodged)
	{
		var flight = new ArrowPassage();
		var step = new ArrowPassage.Segment(10, 0, 14, 0, 120, 0);
		flight.Track(2, 11, 0, step, 100);
		flight.Track(3, 13, 0, step, 100);
		Assert.True(flight.Report(3, 1, 13, 0, 136));
		Assert.False(flight.Ready(136, out _));
		if (!dodged)
		{
			Assert.True(flight.Report(2, 2, 11, 0, 190));
		}
		Assert.True(flight.Ready(101 + ArrowPassage.Window, out var hit));
		Assert.Equal(dodged ? 3UL : 2UL, hit.Player);
		Assert.Equal(dodged ? 1 : 2, hit.Limb);
	}

	[Fact]
	public void OnlyAnEligiblePlayerOnTheRecordedSideOfTheWallCanReport()
	{
		var flight = new ArrowPassage();
		var step = new ArrowPassage.Segment(10, 0, 11, 0, 80, 0);
		flight.Track(2, 11, 0, step, 100);
		flight.Track(3, 48, 0, step, 100);
		Assert.False(flight.Report(3, 1, 10.5f, 0, 102));
		Assert.False(flight.Report(2, 2, 11.1f, 0, 105));
		Assert.False(flight.Report(2, 2, 10.8f, 1, 110));
		Assert.False(flight.Report(2, 2, float.NaN, 0, 111));
		Assert.False(flight.Report(2, -1, 10.8f, 0, 112));
		Assert.True(flight.Report(2, 2, 10.8f, 0, 114));
		flight.Remove(2);
		Assert.True(flight.Ready(115, out var miss));
		Assert.Equal(0UL, miss.Player);
	}

	[Fact]
	public void TheContactWindowSurvivesClockWrapAndDoesNotGrowWithFlightTime()
	{
		var flight = new ArrowPassage();
		var step = new ArrowPassage.Segment(0, 0, 0, 3, 0, 150);
		flight.Track(2, 0, 1, step, int.MaxValue - 80);
		Assert.True(flight.Report(2, 7, 0, 2, int.MinValue + 40));
		Assert.True(flight.Ready(int.MinValue + 42, out var hit));
		Assert.Equal(7, hit.Limb);
		Assert.Equal(150, hit.Vy);
	}
}
