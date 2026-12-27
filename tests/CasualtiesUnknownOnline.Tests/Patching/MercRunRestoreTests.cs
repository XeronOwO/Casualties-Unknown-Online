extern alias GameRef;

using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameAdapter.World;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using NativeWorld = GameRef::WorldGeneration;
using Recipe = GameRef::Recipe;
using NativeRecipes = GameRef::Recipes;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MercRunRestoreTests
{
	[Theory]
	[InlineData(true, true)]
	[InlineData(false, true)]
	[InlineData(false, false)]
	public void Restore_OnlyAnActiveRunRevealsTheScarfAndStopsActivation(bool active, bool eligible)
	{
		var world = (NativeWorld)RuntimeHelpers.GetUninitializedObject(typeof(NativeWorld));
		world.isMercRun = !active;
		world.canStartMercRun = eligible;
		var other = new Recipe { result = new() { id = "scarf" } };
		var scarf = new Recipe { result = new() { id = "mercscarf" }, INT = 0, hasMadeBefore = true };

		Assert.True(Apply(world, [other, scarf], active));

		Assert.Equal(active, world.isMercRun);
		Assert.Equal(eligible && !active, world.canStartMercRun);
		Assert.Equal(active, scarf.specialKnown);
		Assert.False(other.specialKnown);
		Assert.Equal(0, scarf.INT);
		Assert.True(scarf.hasMadeBefore);
	}

	[Theory]
	[InlineData(99, 18)]
	[InlineData(18, 18)]
	[InlineData(7, 7)]
	[InlineData(0, 0)]
	public void Activation_OnlyInitializesTheLockedScarf(int initial, int expected)
	{
		var world = (NativeWorld)RuntimeHelpers.GetUninitializedObject(typeof(NativeWorld));
		var scarf = new Recipe { result = new() { id = "mercscarf" }, INT = initial };
		Assert.True(Apply(world, [scarf], true));
		Assert.True(Apply(world, [scarf], true));
		Assert.True(scarf.specialKnown);
		Assert.Equal(expected, scarf.INT);
	}

	[Fact]
	public void Restore_AnOrdinaryRunPastTheFirstLayerCannotStartAMercRun()
	{
		var world = (NativeWorld)RuntimeHelpers.GetUninitializedObject(typeof(NativeWorld));
		world.biomeDepth = 1;
		world.canStartMercRun = true;
		var scarf = new Recipe { result = new() { id = "mercscarf" } };

		Assert.True(Apply(world, [scarf], false));

		Assert.False(world.isMercRun);
		Assert.False(world.canStartMercRun);
		Assert.False(scarf.specialKnown);
	}

	[Fact]
	public void Restore_MissingScarfStillPreventsRepeatedActivationAndReportsTheLoss()
	{
		var world = (NativeWorld)RuntimeHelpers.GetUninitializedObject(typeof(NativeWorld));
		world.canStartMercRun = true;

		Assert.False(Apply(world, [], true));
		Assert.True(world.isMercRun);
		Assert.False(world.canStartMercRun);
	}

	[Fact]
	public void RecipeRowCaptureAndRestore_PreserveSpecialKnownWithoutChangingIntelligenceRequirement()
	{
		var original = NativeRecipes.recipes;
		RecipeUnlockTable.ClearSharedKnown();
		RecipeUnlockTable.ClearUnlocked();
		try
		{
			var recipe = new Recipe { INT = 17, specialKnown = true };
			NativeRecipes.recipes = [recipe];
			var captured = Assert.Single(RecipeUnlockTable.Capture()!);
			Assert.True(captured.SpecialKnown);
			Assert.False(captured.SharedKnown);
			Assert.Equal(17, captured.IntValue);

			recipe.specialKnown = false;
			recipe.INT = 4;
			var applied = RecipeUnlockTable.Apply([captured], NullLogger.Instance);

			Assert.Equal(1, applied.Applied);
			Assert.True(recipe.specialKnown);
			Assert.Equal(17, recipe.INT);
		}
		finally
		{
			RecipeUnlockTable.ClearSharedKnown();
			RecipeUnlockTable.ClearUnlocked();
			NativeRecipes.recipes = original;
		}
	}

	[Fact]
	public void BlueprintUnlock_ReappliesAfterNativeRecipeTableReplacement()
	{
		var original = NativeRecipes.recipes;
		RecipeUnlockTable.ClearSharedKnown();
		RecipeUnlockTable.ClearUnlocked();
		try
		{
			NativeRecipes.recipes = [new Recipe { INT = 0, hasMadeBefore = true }];
			var captured = Assert.Single(RecipeUnlockTable.Capture()!);
			RecipeUnlockTable.Apply([captured], NullLogger.Instance);

			var replacement = new Recipe { INT = 18, hasMadeBefore = false };
			NativeRecipes.recipes = [replacement];

			Assert.Equal(1, RecipeUnlockTable.ReapplyUnlocked(NativeRecipes.recipes));
			Assert.Equal(0, replacement.INT);
		}
		finally
		{
			RecipeUnlockTable.ClearSharedKnown();
			RecipeUnlockTable.ClearUnlocked();
			NativeRecipes.recipes = original;
		}
	}

	private static bool Apply(NativeWorld world, List<Recipe> recipes, bool active) =>
		(bool)GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter.World.RecipeUnlockTable", throwOnError: true)!
			.GetMethod("ApplyMercRun", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [world, recipes, active])!;
}
