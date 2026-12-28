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
	public void AboveHead_WorksAtScreenOrigin()
	{
		var rect = NameplateLayout.AboveHead(0f, 0f);

		Assert.True(Math.Abs(rect.X - (-(NameplateLayout.Width * 0.5f))) < 0.001f);
		Assert.True(Math.Abs(rect.Y - (-NameplateLayout.Height - NameplateLayout.HeadGapPx)) < 0.001f);
	}
}
