using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

public sealed class MeleeRecoveryTests
{
	[Theory]
	[InlineData(95, 1, true, true, 1)]
	[InlineData(35, 0.6f, true, true, 1)]
	[InlineData(25, 0.5f, true, true, 1.25f)]
	[InlineData(15, 0.25f, true, true, 1.75f)]
	[InlineData(5, 0.145f, true, true, 1.855f)]
	[InlineData(-5, -1, true, true, 2)]
	[InlineData(5, 0.1f, false, true, 1)]
	[InlineData(5, 0.1f, true, false, 1)]
	public void OnlyExertingPhysicalSwingsRecoverMoreSlowly(float stamina, float strength, bool physical, bool spends, float multiplier) =>
		Assert.Equal(multiplier, MeleeRecovery.Multiplier(stamina, strength, physical, spends), 4);
}
