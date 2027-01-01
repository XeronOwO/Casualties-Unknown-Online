using Xunit;
using TraderDock = CasualtiesUnknownOnline.GameAdapter.Patches.PlayerCameraHandleTradeMenuPatch.TraderDock;

namespace CasualtiesUnknownOnline.Tests.World;

public class TraderDockTests
{
	[Theory]
	[InlineData(1440)] // 4:3, in the game's 1080-high canvas units
	[InlineData(1728)]
	[InlineData(1795.33f)]
	[InlineData(1920)]
	[InlineData(2560)]
	public void MerchantAndInventoryRemainReachable(float width)
	{
		var dock = TraderDock.Fit(width);
		var left = dock.Center - 860 * dock.Scale;
		var haggleRight = left + 650 * dock.Scale;
		var reputationLeft = dock.Center - 186.5f * dock.Scale;
		var giveLeft = dock.Center - 128 * dock.Scale;
		var giveRight = dock.Center + 128 * dock.Scale;

		Assert.InRange(dock.Scale, 0.65f, 1f);
		Assert.True(left >= 15.99f);
		Assert.True(haggleRight + 12 <= reputationLeft);
		Assert.True(haggleRight + 12 <= giveLeft);
		Assert.True(giveRight + 11.99f <= dock.Ring - 357);
		Assert.True(dock.Ring + 391 <= width - 16);

		// The unscaled weight display stays above the top slot at any width.
		var headingCenter = (540 + dock.HeadingY(1080)) * dock.Scale;
		Assert.Equal(418, headingCenter, 3);
		Assert.True(headingCenter - 18 > 356 + 18);
	}

	[Fact]
	public void ExtraWidthKeepsTheNativeSpacingAndSize()
	{
		var dock = TraderDock.Fit(2560);
		Assert.Equal(1280, dock.Center);
		Assert.Equal(1, dock.Scale);
		Assert.Equal(1851, dock.Ring);
	}
}
