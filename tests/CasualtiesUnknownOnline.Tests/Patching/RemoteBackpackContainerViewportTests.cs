using System;
using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
public class RemoteBackpackContainerViewportTests
{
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
