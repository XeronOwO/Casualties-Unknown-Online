using System;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

public class NameplateLayoutTests
{
	[Fact]
	public void AboveHead_IsCenteredHorizontallyAndSitsAboveHead()
	{
		var rect = NameplateLayout.AboveHead(100f, 200f);

		Assert.True(Math.Abs(rect.X - (100f - (NameplateLayout.Width * 0.5f))) < 0.001f);
		Assert.True(Math.Abs(rect.Y - (200f - NameplateLayout.Height - NameplateLayout.HeadGapPx)) < 0.001f);
		Assert.Equal(NameplateLayout.Width, rect.Width);
		Assert.Equal(NameplateLayout.Height, rect.Height);
	}

	[Fact]
	public void AboveHead_LeavesHeadGapBetweenLabelBottomAndHead()
	{
		var rect = NameplateLayout.AboveHead(50f, 60f);

		var bottom = rect.Y + rect.Height;
		Assert.True(Math.Abs(bottom - (60f - NameplateLayout.HeadGapPx)) < 0.001f);
	}

	[Theory]
	[InlineData(140f, 108f)]
	[InlineData(220f, 168f)]
	[InlineData(14f, 0f)]
	public void TheNameStaysAboveTheRenderedPoseAndInsideTheViewport(float top, float expectedY)
	{
		var label = NameplateLayout.AboveHead(125f, 200f);
		Assert.Equal(label with { Y = expectedY }, NameplateLayout.ClearBody(label, top));
	}

	[Fact]
	public void ANameClearsBothTheFrameAndTheSendersCaptionUntilTheyExpire()
	{
		var near = new NameplateRect(120, 200, 180, 24);
		var frame = new NameplateRect(300, 190, 72, 78);
		var caption = new NameplateRect(244, 270, 184, 20);
		Assert.Equal(162, NameplateLayout.ClearPings(near, 228, 800, [frame, caption]).Y);
		Assert.Equal(162, NameplateLayout.ClearPings(near with { Y = 269 }, 228, 800, [frame, caption]).Y);
		Assert.Equal(162, NameplateLayout.ClearPings(near with { Y = 269 }, 228, 800, [caption, frame]).Y);
		Assert.Equal(near, NameplateLayout.ClearPings(near, 228, 800, []));
		Assert.Equal(near, NameplateLayout.ClearPings(near, 180, 800, [frame with { X = 320 }]));
	}

	[Theory]
	[InlineData(30, 144)]
	[InlineData(390, 256)]
	public void ANameAtTheCeilingCanStepAside(float x, float expected)
	{
		var near = new NameplateRect(x, 8, 180, 24);
		var frame = new NameplateRect(x + 50, 6, 60, 78);
		Assert.Equal(near with { X = expected }, NameplateLayout.ClearPings(near, 180, 600, [frame]));
	}

	[Fact]
	public void AboveHead_WorksAtScreenOrigin()
	{
		var rect = NameplateLayout.AboveHead(0f, 0f);

		Assert.True(Math.Abs(rect.X - (-(NameplateLayout.Width * 0.5f))) < 0.001f);
		Assert.True(Math.Abs(rect.Y - (-NameplateLayout.Height - NameplateLayout.HeadGapPx)) < 0.001f);
	}
}
