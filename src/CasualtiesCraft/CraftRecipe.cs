using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

/// <summary>Keep the declaration immutable. Only the player's current access may change.</summary>
internal sealed class CraftRecipe(ModRecipeDefinition row, RecipeSpec source, RecipeRules rules, CasualtiesCraftMod mod)
	: IModRecipeDefinition, IModRecipeAccess
{
	public string Id => row.Id;
	public string Kind => row.Kind;
	public int SchemaVersion => row.SchemaVersion;
	public string ResultItemId => row.ResultItemId;
	public bool ResultIsLiquid => row.ResultIsLiquid;
	public int ResultAmount => row.ResultAmount;
	public float ResultCondition => row.ResultCondition;
	public bool DontDrainResultLiquid => row.DontDrainResultLiquid;
	public int Intelligence => row.Intelligence;
	public string Category => row.Category;
	public bool IsRepair => row.IsRepair;
	public List<IModRecipeIngredient> Ingredients => row.Ingredients;

	public bool Enabled => rules.Allows(source) && (!source.Surgery || mod.SurgeryUnlocked);
	public bool AlwaysVisible => mod.SurgeryUnlocked && (source.Surgery
		|| source.Result is Catalog.ModId + ":blueblood" or Catalog.ModId + ":concentratednutrientsolution");
	public bool ExcludeFromRandomBlueprints => source.ExcludeBlueprint;
	public bool StartsCrafted => source.Known;
}
