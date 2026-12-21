using System;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public sealed class OffScreenMarkerLayoutTests
{
	[Theory]
	[InlineData(OffScreenArrowDirection.Left, 52, 448)]
	[InlineData(OffScreenArrowDirection.Right, 1228, 360)]
	[InlineData(OffScreenArrowDirection.Left, 52, 52)]
	[InlineData(OffScreenArrowDirection.Right, 1228, 668)]
	public void SideArrowMovesClearOfThePulseAndItsName(OffScreenArrowDirection edge, float x, float y)
	{
		var layout = new OffScreenMarkerLayout();
		var first = new OffScreenArrowPlacement(x, y, edge);
		var ping = layout.Reserve(first, 1280, 720, 52, 32, 105, 20);
		var peer = layout.Reserve(first with { Y = y + (y < 360 ? 6 : -6) }, 1280, 720, 52, 20, 160, 20);
		Assert.Equal(first, ping.Arrow);
		Assert.Equal(x, peer.Arrow.X);
		Assert.Equal(edge, peer.Arrow.Direction);
		Assert.InRange(peer.Arrow.Y, 52, 668);
		Assert.InRange(peer.Label.Y, 62, 658);
		Assert.True(Math.Abs(peer.Arrow.Y - ping.Arrow.Y) >= 52);
		Assert.True(Math.Abs(peer.Label.Y - ping.Label.Y) >= 24);
		Assert.True(Math.Abs(peer.Arrow.Y - ping.Label.Y) >= 30);
		Assert.True(Math.Abs(peer.Label.Y - ping.Arrow.Y) >= 42);
	}

	[Theory]
	[InlineData(OffScreenArrowDirection.Up, 52, 52)]
	[InlineData(OffScreenArrowDirection.Down, 1228, 668)]
	[InlineData(OffScreenArrowDirection.Up, 640, 52)]
	public void MeasuredCaptionsOnTheHorizontalEdgeStaySeparateAndClamped(OffScreenArrowDirection edge, float x, float y)
	{
		var layout = new OffScreenMarkerLayout();
		var first = new OffScreenArrowPlacement(x, y, edge);
		var ping = layout.Reserve(first, 1280, 720, 52, 32, 180, 20);
		var peer = layout.Reserve(first, 1280, 720, 52, 20, 240, 20);
		Assert.Equal(first, ping.Arrow);
		Assert.Equal(y, peer.Arrow.Y);
		Assert.InRange(peer.Label.X, 172, 1108);
		Assert.True(Math.Abs(peer.Label.X - ping.Label.X) >= 214);
		layout.Clear();
		Assert.Equal(first, layout.Reserve(first, 1280, 720, 52, 20, 240, 20).Arrow);
	}

	[Fact]
	public void MultipleTeammatesAtOneEdgeKeepTheirOwnSlot()
	{
		var layout = new OffScreenMarkerLayout();
		var anchor = new OffScreenArrowPlacement(52, 360, OffScreenArrowDirection.Left);
		var first = layout.Reserve(anchor, 1280, 720, 52, 32, 110, 20);
		var second = layout.Reserve(anchor, 1280, 720, 52, 20, 150, 20);
		var third = layout.Reserve(anchor, 1280, 720, 52, 20, 180, 20);
		Assert.True(Math.Abs(first.Arrow.Y - second.Arrow.Y) >= 52);
		Assert.True(Math.Abs(first.Arrow.Y - third.Arrow.Y) >= 52);
		Assert.True(Math.Abs(second.Arrow.Y - third.Arrow.Y) >= 40);
	}
}
