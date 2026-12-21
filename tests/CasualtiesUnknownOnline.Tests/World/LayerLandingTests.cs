using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class LayerLandingTests
{
	[Fact]
	public void AFlatEntranceKeepsTheNativeColumnAndUsesTheSurfaceNotTheOverlappingCenter()
	{
		var landing = LayerLanding.Find(512, y => y is > 498 and < 505, (x, y) => y == 499 ? 496.1f : null);
		Assert.Equal((0, 496.1f), landing);
	}

	[Fact]
	public void AnUnsupportedEdgeKeepsBothCharactersOnTheNearestWidePlatform()
	{
		var landing = LayerLanding.Find(512, y => y is > 446 and < 460,
			(x, y) => (x, y) switch { (-3, 447) => 444f, (0, 378) => 375f, _ => null });
		Assert.Equal((-3, 444f), landing);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void NoClearToSolidBoundaryDoesNotProposeAnArtificialSpawn(bool empty) =>
		Assert.Null(LayerLanding.Find(64, _ => empty, (_, _) => 0f));

	[Fact]
	public void ADeepDropAloneIsNotAnEntrance() =>
		Assert.Null(LayerLanding.Find(512, y => y > 446, (_, y) => y < 400 ? 375f : null));
}
