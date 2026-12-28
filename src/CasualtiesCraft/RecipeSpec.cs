using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;

namespace CasualtiesCraft;

internal sealed class RecipeSpec
{
	public string Key { get; set; } = "";
	public string Result { get; set; } = "";
	public string Category { get; set; } = "";
	public int Intelligence { get; set; }
	public int Amount { get; set; } = 1;
	public float Condition { get; set; } = 1f;
	public bool Repair { get; set; }
	public bool Liquid { get; set; }
	public bool Known { get; set; }
	public bool Surgery { get; set; }
	public bool ExcludeBlueprint { get; set; }
	public bool Disabled { get; set; }
	public Ingredient[] Ingredients { get; set; } = [];

	internal ModRecipeDefinition Build() => new()
	{
		Id = Catalog.Domain + "recipe." + Key,
		ResultItemId = Result,
		ResultAmount = Amount,
		ResultCondition = Condition,
		ResultIsLiquid = Liquid,
		IsRepair = Repair,
		Category = Category,
		Intelligence = Intelligence,
		Ingredients = Expand()
	};

	private List<IModRecipeIngredient> Expand()
	{
		var result = new List<IModRecipeIngredient>();
		foreach (var ingredient in Ingredients)
		{
			for (var i = 0; i < ingredient.Count; i++)
			{
				result.Add(new ModRecipeIngredient
				{
					ItemId = ingredient.Id,
					IsLiquid = ingredient.Liquid,
					MinimumCondition = ingredient.Minimum,
					Quality = ingredient.Quality,
					QualityAmount = ingredient.Amount,
					DestroyItem = !ingredient.Retain
				});
			}
		}

		return result;
	}

	internal sealed class Ingredient
	{
		public int Count { get; set; } = 1;
		public string Id { get; set; } = "";
		public string Quality { get; set; } = "";
		public float Minimum { get; set; } = 0.9f;
		public float Amount { get; set; } = 1f;
		public bool Liquid { get; set; }
		public bool Retain { get; set; }
	}
}
