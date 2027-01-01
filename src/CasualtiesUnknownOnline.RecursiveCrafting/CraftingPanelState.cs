using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;
using UnityEngine;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>Share the table, one inventory snapshot and one plan per recipe across a UI refresh.</summary>
internal static class CraftingPanelState
{
	internal const string Marker = " (+)";
	private static List<Recipe>? _table;
	private static IReadOnlyList<GameRecipeRow> _rows = [];
	private static Dictionary<string, CraftRecipe[]> _index = [];
	private static readonly Dictionary<string, Recipe> Sources = [];
	private static readonly Dictionary<Recipe, CraftResolution?> Plans = [];
	private static List<CraftStack>? _inventory;
	private static int _frame = -1;
	private static Body? _owner;

	internal static void Invalidate()
	{
		_table = null;
		_inventory = null;
		Plans.Clear();
		Sources.Clear();
	}

	internal static Recipe? FirstStep(CraftResolution plan) =>
		plan.Steps.Count > 0 && Sources.TryGetValue(plan.Steps[0].RecipeId, out var recipe) ? recipe : null;

	internal static bool[]? AvailableIngredients(Recipe recipe)
	{
		var target = Model(recipe);
		if (target == null)
		{
			return null;
		}
		_inventory ??= GameCraftingTable.ReadInventory();
		return CraftChainResolver.AvailableIngredients(target, _index, _inventory);
	}

	internal static CraftResolution? RecursiveState(Recipe recipe)
	{
		var target = Model(recipe);
		if (target == null)
		{
			return null;
		}
		if (Plans.TryGetValue(recipe, out var previous))
		{
			return previous;
		}

		_inventory ??= GameCraftingTable.ReadInventory();
		var result = CraftChainResolver.ResolveIndexed(target, _index, _inventory);
		return Plans[recipe] = result.Reachability == CraftReachability.ThroughSteps ? result : null;
	}

	private static CraftRecipe? Model(Recipe recipe)
	{
		var table = Recipes.recipes;
		if (recipe?.result == null || table == null || PlayerCamera.main == null || PlayerCamera.main.body == null)
		{
			return null;
		}

		if (_table != table || _rows.Count != table.Count || _owner != PlayerCamera.main.body)
		{
			Invalidate();
			_owner = PlayerCamera.main.body;
			_rows = GameCraftingTable.ReadRecipes();
			_index = CraftChainResolver.Index(_rows.Where(row => row.Recipe != null).Select(row => row.Recipe!));
			for (var i = 0; i < _rows.Count; i++)
			{
				if (_rows[i].Recipe is { } model)
				{
					Sources[model.Id] = table[i];
				}
			}
			_table = table;
		}
		if (_frame != Time.frameCount)
		{
			Plans.Clear();
			_inventory = null;
			_frame = Time.frameCount;
		}
		var slot = recipe.index;
		if ((uint)slot >= table.Count || table[slot] != recipe)
		{
			slot = table.IndexOf(recipe);
		}
		return slot >= 0 ? _rows[slot].Recipe : null;
	}
}
