using System.Collections.Generic;

namespace CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;

/// <summary>
/// One craftable recipe in the mod's own model: what it produces and what it consumes. The resolver never
/// mutates a recipe; a chain is a list of these, with the target last.
/// </summary>
public sealed class CraftRecipe(string id, string resultItemId, IReadOnlyList<CraftIngredient> ingredients, int resultAmount = 1,
	float resultCondition = 1f, bool liquidResult = false, float bottleCapacity = 0f)
{
	/// <summary>The recipe's own id (the game's row identity).</summary>
	public string Id { get; } = id;

	/// <summary>The item id one completed craft produces.</summary>
	public string ResultItemId { get; } = resultItemId;

	/// <summary>How many units one completed craft produces.</summary>
	public int ResultAmount { get; } = resultAmount;

	/// <summary>Nominal condition of each produced item before any native skill penalty.</summary>
	public float ResultCondition { get; } = resultCondition;

	/// <summary>Liquid products are volumes, separate from items with the same ID.</summary>
	public bool LiquidResult { get; } = liquidResult;

	/// <summary>Capacity of a new native crafting bottle in millilitres.</summary>
	public float BottleCapacity { get; } = bottleCapacity;

	/// <summary>What one completed craft consumes.</summary>
	public IReadOnlyList<CraftIngredient> Ingredients { get; } = ingredients;
}
