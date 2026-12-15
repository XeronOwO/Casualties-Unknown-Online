using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>Share a single inventory read across one synchronous native list refresh.</summary>
internal static class CraftingPanelState
{
	internal const string Marker = " (+)";
	private static List<Recipe>? _table;
	private static IReadOnlyList<GameRecipeRow> _rows = [];
	private static Dictionary<string, CraftRecipe[]> _index = [];
	private static List<CraftStack>? _inventory;
	private static int _refreshDepth;

	internal static void BeginRefresh()
	{
		if (_refreshDepth++ == 0)
		{
			_table = null;
		}
	}

	internal static void EndRefresh()
	{
		if (--_refreshDepth == 0)
		{
			_inventory = null;
		}
	}

	internal static CraftResolution? RecursiveState(Recipe recipe)
	{
		var table = Recipes.recipes;
		if (recipe?.result == null || table == null || PlayerCamera.main == null || PlayerCamera.main.body == null)
		{
			return null;
		}

		var slot = recipe.index;
		if ((uint)slot >= table.Count || table[slot] != recipe)
		{
			slot = table.IndexOf(recipe);
			if (slot < 0)
			{
				return null;
			}
		}
		if (_table != table || _rows.Count != table.Count)
		{
			_rows = GameCraftingTable.ReadRecipes();
			_index = CraftChainResolver.Index(_rows.Where(row => row.Recipe != null).Select(row => row.Recipe!));
			_table = table;
		}
		if (_rows[slot].Recipe is not { } target)
		{
			return null;
		}

		var inventory = _refreshDepth > 0 ? _inventory ??= GameCraftingTable.ReadInventory() : GameCraftingTable.ReadInventory();
		var result = CraftChainResolver.ResolveIndexed(target, _index, inventory);
		return result.Reachability == CraftReachability.ThroughSteps ? result : null;
	}
}
