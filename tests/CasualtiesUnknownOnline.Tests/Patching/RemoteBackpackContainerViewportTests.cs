using System;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
public class RemoteBackpackContainerViewportTests
{
	[Theory]
	[InlineData(660f, 940f, 555f, 725f, 1280f, 73f)]
	[InlineData(895f, 1175f, 1040f, 1210f, 1280f, -143f)]
	[InlineData(40f, 320f, 5f, 175f, 1280f, 143f)]
	[InlineData(30f, 310f, 120f, 290f, 360f, 0f)]
	public void LiquidTooltipClearsTheDialOnTheNearestAvailableSideOrUsesTheOtherAxis(
		float start, float end, float low, float high, float viewport, float expected)
	{
		var type = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Patches.RemoteLiquidTransferPanel", throwOnError: true)!;
		var clear = type.GetMethod("ClearAxis", BindingFlags.NonPublic | BindingFlags.Static)!;
		Assert.Equal(expected, (float)clear.Invoke(null, [start, end, low, high, viewport, 8f])!);
	}

	[Theory]
	[InlineData(126f, 618f, 720f, 0f)]
	[InlineData(358f, 849f, 720f, -129f)]
	[InlineData(-170f, 322f, 720f, 170f)]
	[InlineData(1198f, 1332f, 1280f, -52f)]
	[InlineData(-120f, 380f, 360f, -20f)]
	public void FitsTheNativePanelByTranslationAndKeepsTheTopWhenItCannotAllFit(
		float min, float max, float viewport, float expected)
	{
		var type = GameAssemblyHost.Adapter.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Patches.RemoteBackpackContainerViewportPatch", throwOnError: true)!;
		var fit = type.GetMethod("FitAxis", BindingFlags.NonPublic | BindingFlags.Static)
			?? throw new InvalidOperationException("Container viewport translation was not found.");
		Assert.Equal(expected, (float)fit.Invoke(null, [min, max, viewport])!);
	}
}
