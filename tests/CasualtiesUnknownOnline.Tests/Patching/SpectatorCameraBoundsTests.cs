using System.Reflection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public sealed class SpectatorCameraBoundsTests
{
	[Theory]
	[InlineData(0, 504.615f, 24, 5f / 3f, 0, 488)]
	[InlineData(0, -510, 24, 5f / 3f, 0, -488)]
	[InlineData(-500, -511, 18, 16f / 9f, -480, -494)]
	[InlineData(511, 509, 30, 4f / 3f, 472, 482)]
	[InlineData(511, -511, 36, 21f / 9f, 428, -476)]
	[InlineData(-243.5f, 164, 48, 2, -243.5f, 164)]
	[InlineData(3, -15, 400, 2, 0, -15)]
	[InlineData(3, -15, 620, 1, 0, 0)]
	public void FollowKeepsTheVisibleRectangleInsideTheLayer(float x, float y, float size, float aspect, float expectedX, float expectedY)
	{
		var patch = GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Patches.PlayerCameraHandleCameraPositionPatch", true)!;
		var calculator = patch.GetMethod("FollowCenter", BindingFlags.NonPublic | BindingFlags.Static);
		Assert.NotNull(calculator);
		var (actualX, actualY) = ((float, float))calculator.Invoke(null, [x, y, 1024f, 1024f, size, aspect])!;
		Assert.Equal(expectedX, actualX, 3);
		Assert.Equal(expectedY, actualY, 3);
	}
}
