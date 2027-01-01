using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.RecursiveCrafting.Core.Crafting;
using Microsoft.Extensions.Logging;
using static CasualtiesUnknownOnline.RecursiveCrafting.RecursiveCraftingGate;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>
/// The mod's first consumer: <c>/craftchain &lt;item&gt;</c> on the local console answers the ticket's question
/// for a real recipe and a real body — craftable now, reachable through steps (and which), or not craftable and
/// why. With no argument it names what the table holds, so a player can find the id to ask about. Local only:
/// nothing here crosses the wire, and the console prints the same sentence the future panel state will use
/// (<see cref="CraftChainReport"/>).
/// </summary>
internal static class RecursiveCraftingCommand
{
	internal static ConsoleAnswer Execute(ICommandInvocation context)
	{
		var rows = GameCraftingTable.ReadRecipes();
		var supported = rows.Where(row => row.Recipe is not null).Select(row => row.Recipe!).ToList();

		if (context.Arguments.Count == 0 || string.IsNullOrWhiteSpace(context.Arguments[0]))
		{
			return ConsoleAnswer.Ok(DescribeTable(rows, supported));
		}

		var query = context.Arguments[0].Trim();
		var target = supported.FirstOrDefault(recipe =>
			string.Equals(recipe.Id, query, StringComparison.OrdinalIgnoreCase)
			|| string.Equals(recipe.ResultItemId, query, StringComparison.OrdinalIgnoreCase));
		if (target is null)
		{
			var skipped = rows.FirstOrDefault(row => row.Recipe is null
				&& string.Equals(row.ResultItemId, query, StringComparison.OrdinalIgnoreCase));
			return ConsoleAnswer.Refused(skipped is not null
				? Text("unsupported", "Cannot plan the recipe for {0} yet.", query)
				: Text("unknown", "No recipe produces {0}.", query));
		}

		var inventory = GameCraftingTable.ReadInventory();
		var resolution = CraftChainResolver.Resolve(target, supported, inventory);
		RecursiveCraftingGate.Log?.LogInformation(
			$"[Recursive] resolved {target.Id} against {inventory.Count} accessible item(s): {CraftChainReport.Describe(target.Id, resolution)}");
		var name = Label(target.ResultItemId);
		return ConsoleAnswer.Ok(resolution.Reachability switch
		{
			CraftReachability.Now => Text("now", "You can craft {0} now.", name),
			CraftReachability.ThroughSteps => Text("chain", "Crafting {0} will make these materials in order: {1}.", name, Steps(resolution)),
			CraftReachability.SearchLimit => Text("limit", "Too many crafting paths to determine whether you can make {0}.", name),
			_ => Text("missing", "Cannot craft {0}. Missing {1}.", name, Label(resolution.Blocker ?? "?")),
		});
	}

	internal static string Steps(CraftResolution result) => string.Join(", ", result.Steps.Select((step, index) =>
		$"{index + 1}. {Label(step.RecipeId.Split('#')[0])}" + (step.Times > 1 ? $" x{step.Times}" : "")));

	private static string Label(string id) => Item.GlobalItems?.ContainsKey(id) == true ? Locale.GetItem(id)
		: Liquids.Registry?.ContainsKey(id) == true ? Locale.GetOther(id) : id;

	private static string DescribeTable(IReadOnlyList<GameRecipeRow> rows, IReadOnlyList<CraftRecipe> supported)
	{
		var ids = string.Join(", ", supported.Select(recipe => recipe.ResultItemId).Distinct(StringComparer.Ordinal).Take(5));
		return Text("table", "{1} of {0} recipes supported. Use /craftchain <itemId>, for example {2}.", rows.Count, supported.Count, ids);
	}
}
