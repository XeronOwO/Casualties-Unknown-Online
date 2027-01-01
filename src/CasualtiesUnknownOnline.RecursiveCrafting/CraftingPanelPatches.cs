using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CasualtiesUnknownOnline.RecursiveCrafting;

/// <summary>Extend the native list, tooltip, material checklist and craft action.</summary>
internal static class CraftingPanelPatches
{
	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.RefreshRecipeList))]
	internal static class RecipeListPatch
	{
		private static void Prefix() => CraftingPanelState.Invalidate();
	}

	// The list sorts ready recipes first. Apply the same rule to its periodic colour refresh.
	// Never return synthetic Item objects from the game's material or replication queries.
	[HarmonyPatch]
	internal static class RecipeChoicePatch
	{
		private static IEnumerable<MethodBase> TargetMethods()
		{
			const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public;
			yield return typeof(PlayerCamera).GetNestedTypes(flags).Append(typeof(PlayerCamera))
				.SelectMany(type => type.GetMethods(flags | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
				.Single(method => method.Name.Contains(nameof(PlayerCamera.RefreshRecipeList), StringComparison.Ordinal)
					&& method.ReturnType == typeof((Recipe, bool))
					&& method.GetParameters() is [{ ParameterType: var parameter }] && parameter == typeof(Recipe));
			var frame = Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame, CasualtiesUnknownOnline.GameAdapter");
			if (frame?.GetMethod("Evaluate", BindingFlags.NonPublic | BindingFlags.Static) is { } refresh)
			{
				yield return refresh;
			}
		}

		private static void Postfix(ref (Recipe Recipe, bool Ready) __result)
		{
			__result.Ready = __result.Ready || CraftingPanelState.RecursiveState(__result.Recipe) != null;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.IngredientTextForRecipe))]
	internal static class ChecklistPatch
	{
		private static void Postfix(PlayerCamera __instance, Recipe recipe, bool condense, ref string __result) =>
			__result = CraftingMaterialIcons.Mark(__instance, recipe, condense, __result);
	}

	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.TryCraft))]
	internal static class TryCraftPatch
	{
		private static PlayerCamera? _busy;

		private static bool Prefix(PlayerCamera __instance)
		{
			if (_busy == __instance)
			{
				return false;
			}
			CraftingPanelState.Invalidate();
			var target = Recipes.recipes[__instance.selectedRecipe];
			if (target.GetItemsForRecipe() != null || CraftingPanelState.RecursiveState(target) is not { } plan)
			{
				return true;
			}

			__instance.StartCoroutine(Craft(__instance, __instance.body, target, plan.Steps.Count));
			return false;
		}

		private static IEnumerator Craft(PlayerCamera camera, Body body, Recipe target, int remaining)
		{
			_busy = camera;
			try
			{
				while (camera && camera == PlayerCamera.main && camera.body == body && body && body.alive && body.conscious
					&& camera.craftingPanel.activeInHierarchy && camera.selectedRecipe == target.index
					&& (uint)target.index < Recipes.recipes.Count && Recipes.recipes[target.index] == target && target.visible)
				{
					if (target.GetItemsForRecipe() != null)
					{
						target.TryMake();
						yield return null;
						break;
					}

					// A teammate can pick up a material or a skill roll can spoil a product.
					// Require real progress. Never retry a failed step at the player's expense.
					var plan = CraftingPanelState.RecursiveState(target);
					if (plan == null || plan.Steps.Count > remaining || CraftingPanelState.FirstStep(plan) is not { } next
						|| next.GetItemsForRecipe() == null)
					{
						camera.PlayUISound(PlayerCamera.UISoundType.Deny, 1f);
						break;
					}
					remaining = plan.Steps.Count - 1;
					next.TryMake();
					// Unity retires spent items at the end of the frame. Each native craft
					// keeps its own report, experience, sound and skill checks.
					yield return null;
					CraftingPanelState.Invalidate();
				}
			}
			finally
			{
				_busy = null;
				if (camera && camera == PlayerCamera.main && camera.body == body && body && camera.craftingPanel.activeInHierarchy)
				{
					camera.RefreshRecipeList();
				}
			}
		}
	}

	/// <summary>The row text: <c>PlayerCamera.RefreshRecipeList</c> writes <c>recipe.fullName</c> into it.</summary>
	[HarmonyPatch(typeof(Recipe), "get_fullName")]
	internal static class RecipeFullNamePatch
	{
		private static void Postfix(Recipe __instance, ref string __result)
		{
			if (!string.IsNullOrEmpty(__result) && CraftingPanelState.RecursiveState(__instance) is not null)
			{
				__result += CraftingPanelState.Marker;
			}
		}
	}

	/// <summary>The tooltip body: the native tooltip shows <c>recipe.description</c>, so the steps land there.</summary>
	[HarmonyPatch(typeof(Recipe), "get_description")]
	internal static class RecipeDescriptionPatch
	{
		private static void Postfix(Recipe __instance, ref string __result)
		{
			if (CraftingPanelState.RecursiveState(__instance) is not { } resolution)
			{
				return;
			}

			var steps = RecursiveCraftingCommand.Steps(resolution);
			if (steps.Length == 0)
			{
				return;
			}

			__result = (__result ?? string.Empty) + "\n\n" + RecursiveCraftingGate.Text("steps", "Craft in this order: {0}", steps);
		}
	}
}
