using System;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Run;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Loading;

public sealed class LoadingPartyLayoutTests
{
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void TheWholeGroupFitsWithoutCoveringTheProgressLine(bool pod)
	{
		foreach (var count in new[] { 2, 3, 4, 5, 8, 12, 32, 64 })
		{
			var seats = Enumerable.Range(0, count).Select(i => LoadingPartyLayout.Seat(i, count, pod)).ToArray();
			Assert.Equal(count, seats.Distinct().Count());
			foreach (var seat in seats)
			{
				Assert.InRange(seat.X - 38 * seat.Scale, 0f, 320f);
				Assert.InRange(seat.X + 38 * seat.Scale, 0f, pod ? 115f : 320f);
				Assert.InRange(seat.Y - 54 * seat.Scale, pod ? 62f : 0f, 152f);
				Assert.InRange(seat.Y, 0f, 152f);
				Assert.InRange(seat.Scale, 0.01f, 1f);
				Assert.DoesNotContain(seats, other => other != seat
					&& Math.Abs(seat.X - other.X) < 58 * seat.Scale
					&& Math.Abs(seat.Y - other.Y) < 45 * seat.Scale);
			}
		}
	}

	[Fact]
	public void APairFacesInwardAndKeepsNativeSizeOnOpenGround()
	{
		foreach (var pod in new[] { false, true })
		{
			var left = LoadingPartyLayout.Seat(0, 2, pod);
			var right = LoadingPartyLayout.Seat(1, 2, pod);
			Assert.True(left.X < right.X);
			Assert.False(left.Mirror);
			Assert.True(right.Mirror);
			Assert.Equal(left.Scale, right.Scale);
			Assert.Equal(left.Y, right.Y);
			if (!pod)
			{
				Assert.Equal(1f, left.Scale);
			}
		}
	}
}
