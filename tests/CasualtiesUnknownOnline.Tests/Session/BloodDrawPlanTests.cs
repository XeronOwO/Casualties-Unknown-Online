using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class BloodDrawPlanTests
{
	[Theory]
	[InlineData(0f, 70f)]
	[InlineData(250f, 80f)]
	public void DrawAddsOnlyFreeVolumeAndPreservesBagIdentityFields(float initialWater, float expectedBlood)
	{
		var bag = new ItemData(initialWater / 750f, true, 3,
			initialWater == 0f ? [] : [new ItemLiquidStack("water", initialWater)], [], "donor bag", 4);
		Assert.True(BloodDrawPlan.TryBuild(bag, 750f, 100f, out var filled, out var blood));
		Assert.Equal(expectedBlood, blood);
		Assert.Equal(1f, filled.Condition);
		Assert.Equal(bag.SlotIndex, filled.SlotIndex);
		Assert.Equal(bag.Favourited, filled.Favourited);
		Assert.Equal(bag.Label, filled.Label);
		Assert.Equal(bag.ColorSwatch, filled.ColorSwatch);
		Assert.Equal(new ItemLiquidStack("blood", 750f - initialWater), filled.Liquids[filled.Liquids.Count - 1]);
		Assert.Equal(initialWater == 0f ? 0 : 1, bag.Liquids.Count);
		if (initialWater > 0f)
		{
			Assert.Equal(bag.Liquids[0], filled.Liquids[0]);
		}
	}

	[Fact]
	public void ExistingBloodMergesAndNativeThresholdIsInclusive()
	{
		var bag = new ItemData(0.5f, false, 0, [new ItemLiquidStack("blood", 500f)], []);
		Assert.True(BloodDrawPlan.TryBuild(bag, 750f, -50f, out var filled, out var blood));
		Assert.Equal(-60f, blood);
		Assert.Equal(new ItemLiquidStack("blood", 750f), Assert.Single(filled.Liquids));
		Assert.Equal(500f, Assert.Single(bag.Liquids).Amount);
	}

	[Theory]
	[InlineData(750f, 100f)]
	[InlineData(800f, 100f)]
	[InlineData(-1f, 100f)]
	[InlineData(float.NaN, 100f)]
	[InlineData(0f, float.PositiveInfinity)]
	[InlineData(0f, -50.01f)]
	public void RefusalDoesNotChangeEitherOperand(float liquid, float blood)
	{
		var bag = new ItemData(0f, false, 0, [new ItemLiquidStack("blood", liquid)], []);
		Assert.False(BloodDrawPlan.TryBuild(bag, 750f, blood, out var filled, out var after));
		Assert.Equal(bag, filled);
		Assert.Equal(blood, after);
	}
}
