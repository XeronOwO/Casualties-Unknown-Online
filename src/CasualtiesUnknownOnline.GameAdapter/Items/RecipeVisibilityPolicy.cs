namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>The game's recipe visibility boundary, kept pure for focused verification.</summary>
internal static class RecipeVisibilityPolicy
{
	/// <summary>A table scan is needed for the first observation or after local Intelligence changes.</summary>
	internal static bool ShouldScan(int? previousIntelligence, int currentIntelligence) => previousIntelligence != currentIntelligence;

	/// <summary>Only a skill-gated recipe newly visible through Intelligence becomes shared knowledge.</summary>
	internal static bool ShouldShareSkillVisibility(int recipeIntelligence, bool specialKnown) => recipeIntelligence > 0 && !specialKnown;

	/// <summary>Matches <c>Recipe.visible</c>: a recipe is visible when local INT is no more than three below its requirement.</summary>
	internal static bool IsVisibleAtIntelligence(int playerIntelligence, int recipeIntelligence) =>
		playerIntelligence - recipeIntelligence >= -3;
}
