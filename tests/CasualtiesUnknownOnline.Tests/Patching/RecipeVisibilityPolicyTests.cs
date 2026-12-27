using CasualtiesUnknownOnline.GameAdapter.Items;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

public sealed class RecipeVisibilityPolicyTests
{
	[Theory]
	[InlineData(null, 5, true)]
	[InlineData(5, 5, false)]
	[InlineData(5, 6, true)]
	public void ScanRunsForFirstObservationAndIntelligenceChanges(int? previousIntelligence, int currentIntelligence, bool expected) =>
		Assert.Equal(expected, RecipeVisibilityPolicy.ShouldScan(previousIntelligence, currentIntelligence));

	[Theory]
	[InlineData(0, false, false)]
	[InlineData(8, false, true)]
	[InlineData(8, true, false)]
	public void OnlySkillGatedUnknownRecipesBecomeSharedVisibility(int recipeIntelligence, bool specialKnown, bool expected) =>
		Assert.Equal(expected, RecipeVisibilityPolicy.ShouldShareSkillVisibility(recipeIntelligence, specialKnown));

	[Theory]
	[InlineData(5, 8, true)]
	[InlineData(5, 9, false)]
	[InlineData(9, 12, true)]
	[InlineData(9, 13, false)]
	[InlineData(18, 99, false)]
	public void IntelligenceVisibilityMatchesTheNativeThreePointBoundary(int playerIntelligence, int recipeIntelligence, bool expected) =>
		Assert.Equal(expected, RecipeVisibilityPolicy.IsVisibleAtIntelligence(playerIntelligence, recipeIntelligence));
}
