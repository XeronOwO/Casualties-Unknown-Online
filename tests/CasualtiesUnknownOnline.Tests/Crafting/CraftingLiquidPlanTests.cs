using System.Collections.Generic;
using CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Crafting;

public class CraftingLiquidPlanTests
{
	private static readonly CraftRecipe Rope = new("rope", "rope",
		[CraftIngredient.OfQuality("foliage", 0), CraftIngredient.OfQuality("foliage", 0)]);
	private static readonly CraftRecipe Fluid = new("biochem#1", "biochem", [new CraftIngredient("fruit", totalCondition: 0)],
		resultCondition: 10f, liquidResult: true, bottleCapacity: 100f);
	private static readonly CraftRecipe Canteen = new("canteen", "canteen",
		[new CraftIngredient("plastic"), new CraftIngredient("plastic"), new CraftIngredient("rope"), CraftIngredient.Liquid("biochem", 10)]);

	[Fact]
	public void MissingPlasticDoesNotHideRopeButOneFruitCannotSupplyTwoRecipes()
	{
		var thread = new CraftRecipe("thread", "thread", [new CraftIngredient("fruit")]);
		var pattern = new CraftRecipe("kit", "kit", [.. Canteen.Ingredients, new CraftIngredient("thread")]);
		var lines = CraftChainResolver.AvailableIngredients(pattern, CraftChainResolver.Index([Rope, Fluid, thread]),
			[new CraftStack("plastic", 1, 1), new CraftStack("leaf", 2, 1, "foliage"), new CraftStack("fruit", 1, 1)]);
		Assert.Equal([true, false, true, true, false], lines);
	}

	[Fact]
	public void FailedIntermediateDoesNotReserveStockForTheRemainingChecklist()
	{
		var impossible = new CraftRecipe("jam", "jam", [new CraftIngredient("fruit"), new CraftIngredient("sugar")]);
		var pattern = new CraftRecipe("kit", "kit", [new CraftIngredient("jam"), CraftIngredient.Liquid("biochem", 10)]);
		var lines = CraftChainResolver.AvailableIngredients(pattern, CraftChainResolver.Index([impossible, Fluid]),
			[new CraftStack("fruit", 1, 1)]);
		Assert.Equal([false, true], lines);
	}

	[Theory]
	[InlineData(2, 2, 1, CraftReachability.ThroughSteps)]
	[InlineData(1, 2, 1, CraftReachability.Unreachable)]
	[InlineData(2, 1, 1, CraftReachability.Unreachable)]
	[InlineData(2, 2, 0, CraftReachability.Unreachable)]
	public void CanteenPlansBothMissingProductsExactlyOnce(int plastic, int fibre, int fruit, CraftReachability expected)
	{
		var plan = CraftChainResolver.Resolve(Canteen, [Rope, Fluid, Canteen],
			[new CraftStack("plastic", plastic, 1), new CraftStack("leaf", fibre, 1, "foliage"), new CraftStack("fruit", fruit, 1)]);
		Assert.Equal(expected, plan.Reachability);
		if (expected == CraftReachability.ThroughSteps)
		{
			Assert.Equal([new CraftStep("rope", 1), new CraftStep("biochem#1", 1)], plan.Steps);
		}
		else
		{
			Assert.Empty(plan.Steps);
		}
	}

	[Fact]
	public void APhysicalItemWithTheSameNameCannotSupplyFluid()
	{
		var target = new CraftRecipe("drink", "drink", [CraftIngredient.Liquid("biochem", 10f)]);
		var solid = new CraftRecipe("solid", "biochem", [new CraftIngredient("fruit")]);
		var fruit = new CraftStack("fruit", 1, 1);
		Assert.Equal(CraftReachability.Unreachable, CraftChainResolver.Resolve(target, [solid], [fruit]).Reachability);
		var tool = new CraftRecipe("tool", "tool", [new CraftIngredient("biochem")]);
		Assert.Equal(CraftReachability.Unreachable, CraftChainResolver.Resolve(tool, [Fluid], [fruit]).Reachability);
	}

	[Theory]
	[InlineData(100, 1, CraftReachability.ThroughSteps)]
	[InlineData(0, 1, CraftReachability.Unreachable)]
	[InlineData(10, 1, CraftReachability.Unreachable)]
	[InlineData(0, 2, CraftReachability.ThroughSteps)]
	public void OnlyACompatibleCarriedVesselReceivesATopUp(float capacity, int fruit, CraftReachability expected)
	{
		var target = new CraftRecipe("drink", "drink", [CraftIngredient.Liquid("biochem", 15)]);
		var vessel = new CraftStack("flask", 1, 1, [], false, new Dictionary<string, float> { ["biochem"] = 5 }, liquidCapacity: capacity);
		var plan = CraftChainResolver.Resolve(target, [Fluid], [vessel, new CraftStack("fruit", fruit, 1)]);
		Assert.Equal(expected, plan.Reachability);
		if (expected == CraftReachability.ThroughSteps)
		{
			Assert.Equal(fruit, plan.Steps.Count);
		}
		Assert.Equal(5f, vessel.Liquids!["biochem"]);
	}

	[Fact]
	public void AChainCannotSpendItsFruitTwiceOrReplenishItself()
	{
		var root = new CraftRecipe("root", "root", [new CraftIngredient("fruit"), CraftIngredient.Liquid("biochem", 10f)]);
		var cycle = new CraftRecipe("reverse", "fruit", [CraftIngredient.Liquid("biochem", 10f)]);
		var plan = CraftChainResolver.Resolve(root, [cycle, Fluid], [new CraftStack("fruit", 1, 1)]);
		Assert.Equal(CraftReachability.Unreachable, plan.Reachability);
		Assert.Empty(plan.Steps);
	}

	[Fact]
	public void AFailedSmallBatchLeavesFruitForTheLargerAlternative()
	{
		var root = new CraftRecipe("root", "root", [CraftIngredient.Liquid("biochem", 20)]);
		var large = new CraftRecipe("biochem#2", "biochem", Fluid.Ingredients, resultCondition: 25f, liquidResult: true);
		var plan = CraftChainResolver.Resolve(root, [Fluid, large], [new CraftStack("fruit", 1, 1)]);
		Assert.Equal([new CraftStep("biochem#2", 1)], plan.Steps);
	}
}
