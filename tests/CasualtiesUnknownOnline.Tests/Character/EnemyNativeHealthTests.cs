using CasualtiesUnknownOnline.GameAdapter.Character;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Character;

public class EnemyNativeHealthTests
{
	[Theory]
	[InlineData(100f, 100f)]
	[InlineData(0f, 0f)]
	[InlineData(-0.01f, 0f)]
	[InlineData(-250f, 0f)]
	public void FiniteNativeHealth_MapsOverkillToZero(float native, float synchronized)
		=> Assert.Equal(synchronized, EnemyNativeHealth.ToSynchronizedValue(native));

	[Fact]
	public void NonFiniteNativeHealth_RemainsInvalidForKernelValidation()
	{
		Assert.True(float.IsNaN(EnemyNativeHealth.ToSynchronizedValue(float.NaN)));
		Assert.Equal(float.PositiveInfinity, EnemyNativeHealth.ToSynchronizedValue(float.PositiveInfinity));
		Assert.Equal(float.NegativeInfinity, EnemyNativeHealth.ToSynchronizedValue(float.NegativeInfinity));
	}
}
