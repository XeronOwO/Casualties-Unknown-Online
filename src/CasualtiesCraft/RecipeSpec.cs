using System;
using System.Collections.Generic;
using System.IO;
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

	internal string ShortName => RegistrationPath().Substring("recipe.".Length);

	internal ModRecipeDefinition Build() => new()
	{
		Id = RegistrationPath(),
		ResultItemId = Result,
		ResultAmount = Amount,
		ResultCondition = Condition,
		ResultIsLiquid = Liquid,
		IsRepair = Repair,
		Category = Category,
		Intelligence = Intelligence,
		Ingredients = Expand()
	};

	private string RegistrationPath()
	{
		if (!ContentId.TryParse(Key, out var id) || id.ToString() != Key || id.Namespace != Catalog.ModId
			|| !id.Path.StartsWith("recipe.", StringComparison.Ordinal)
			|| !ContentId.IsValidPath(id.Path.Substring("recipe.".Length)))
		{
			throw new InvalidDataException($"Invalid CasualtiesCraft recipe key '{Key}'.");
		}

		return id.Path;
	}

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
		public float Minimum { get; set; }
		public float Amount { get; set; } = 1f;
		public bool Liquid { get; set; }
		public bool Retain { get; set; }
	}
}
