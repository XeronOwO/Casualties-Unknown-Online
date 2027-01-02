using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.Items;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Crafting operation hooks — the ONE-operation-ONE-report funnels. Each
/// patch's prefix opens the operation (a Craft scope + the pre-state snapshot
/// via PatchBridge), the postfix commits the terminal state as one
/// CraftReportMsg. The scope silences the sub-hooks (material DropItem /
/// product PickUpItem / container loads); the end-of-frame destroys ride the
/// destroy-claim set (Unity's Object.Destroy is deferred, so OnDestroy fires
/// after the scope closed — ShouldSuppressDestroy consumes the claim). The
/// state crosses prefix → postfix via Harmony __state (per-call state, never
/// a static field).
/// </summary>
internal static class CraftingPatches
{
	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.RefreshRecipeList))]
	internal static class RecipeFramePatch
	{
		private static readonly FieldInfo? RecipeObjectsField = AccessTools.Field(typeof(PlayerCamera), "recipeObjects");

		internal static bool RowPoolingReady { get; private set; }

		// An availability check enumerates every carried item and scans nearby colliders.
		// Drop unrelated names before the native sort asks for availability. Leave its
		// final predicate, item-filter path, visibility rules and selection untouched.
		internal static List<Recipe> SearchCandidates(Item? itemFilter, PlayerCamera camera)
		{
			var candidates = Recipes.GetVisibleRecipes(itemFilter);
			var query = camera.recipeFilter;
			if (itemFilter || string.IsNullOrEmpty(query))
			{
				return candidates;
			}

			// The optional Pinyin extension participates through this same native overload.
			return candidates.FindAll(recipe => recipe.simpleName.Contains(query, StringComparison.OrdinalIgnoreCase));
		}

		private static void Prefix(PlayerCamera __instance)
		{
			if (!RowPoolingReady || __instance.recipeListContent == null || RecipeObjectsField?.FieldType != typeof(List<GameObject>))
			{
				return;
			}

			var content = __instance.recipeListContent.gameObject;
			var pool = content.GetComponent<RecipeRowPool>() ?? content.AddComponent<RecipeRowPool>();
			pool.ReturnRows(RecipeObjectsField.GetValue(__instance) as List<GameObject>);
			RecipeObjectsField.SetValue(__instance, new List<GameObject>());
		}

		// Capture the actual recipe at the listener's index read, before the row enters
		// recipeObjects. No second sort or lookup by localized (and non-unique) names.
		// The native factory and tooltip sites are replaced only when each unique
		// expected call exists. Otherwise the native destroy/create lifecycle remains.
		internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			var code = new List<CodeInstruction>(instructions);
			var index = AccessTools.Field(typeof(Recipe), nameof(Recipe.index));
			var add = AccessTools.Method(typeof(List<GameObject>), nameof(List<GameObject>.Add));
			var create = AccessTools.Method(typeof(Utils), nameof(Utils.Create), [typeof(string), typeof(Transform)]);
			var addTooltip = AccessTools.Method(typeof(GameObject), nameof(GameObject.AddComponent), Type.EmptyTypes)?.MakeGenericMethod(typeof(UITooltip));
			var createSites = new List<int>();
			var tooltipSites = new List<int>();
			for (var instructionIndex = 0; instructionIndex < code.Count; instructionIndex++)
			{
				if (create != null && code[instructionIndex].Calls(create))
				{
					createSites.Add(instructionIndex);
				}
				if (addTooltip != null && code[instructionIndex].Calls(addTooltip))
				{
					tooltipSites.Add(instructionIndex);
				}
			}
			var read = code.FindIndex(op => op.LoadsField(index));
			var append = code.FindIndex(op => op.Calls(add));
			if (read < 0 || append <= read || read != code.FindLastIndex(op => op.LoadsField(index))
				|| append != code.FindLastIndex(op => op.Calls(add)))
			{
				RowPoolingReady = false;
				return code;
			}

			var poolSitesMatch = createSites.Count == 1 && tooltipSites.Count == 1
				&& createSites[0] < tooltipSites[0] && tooltipSites[0] < append;
			RowPoolingReady = poolSitesMatch;

			if (poolSitesMatch)
			{
				code[createSites[0]].opcode = OpCodes.Call;
				code[createSites[0]].operand = AccessTools.Method(typeof(RecipeRowPool), nameof(RecipeRowPool.CreateOrReuse));
				code[tooltipSites[0]].opcode = OpCodes.Call;
				code[tooltipSites[0]].operand = AccessTools.Method(typeof(RecipeRowPool), nameof(RecipeRowPool.GetOrAddTooltip));
			}

			var recipe = generator.DeclareLocal(typeof(Recipe));
			var bind = AccessTools.Method(typeof(RecipeAvailabilityFrame), nameof(RecipeAvailabilityFrame.Bind));
			code.InsertRange(append, [
				new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(code[append]),
				new CodeInstruction(OpCodes.Ldloc, recipe),
				new CodeInstruction(OpCodes.Call, bind)
			]);
			code.InsertRange(read, [
				new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(code[read]),
				new CodeInstruction(OpCodes.Stloc, recipe)
			]);
			var visible = AccessTools.Method(typeof(Recipes), nameof(Recipes.GetVisibleRecipes), [typeof(Item)]);
			var scan = code.FindIndex(op => op.Calls(visible));
			if (scan >= 0 && scan < read && scan == code.FindLastIndex(op => op.Calls(visible)))
			{
				code[scan].operand = AccessTools.Method(typeof(RecipeFramePatch), nameof(SearchCandidates));
				code.Insert(scan, new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[scan]));
			}
			return code;
		}
	}

	[HarmonyPatch(typeof(RecipeItem), nameof(RecipeItem.GetMatchingItem))]
	internal static class IngredientMatchPatch
	{
		// Both native recipe scans share this exclusion test. Keep the list untouched:
		// this same item may supply liquid to the next line of the same recipe.
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var contains = AccessTools.Method(typeof(List<Item>), nameof(List<Item>.Contains));
			var exclude = AccessTools.Method(typeof(IngredientMatchPatch), nameof(Excluded));
			var sites = 0;
			foreach (var instruction in instructions)
			{
				if (instruction.Calls(contains))
				{
					sites++;
					instruction.opcode = OpCodes.Ldarg_0;
					instruction.operand = null;
					yield return instruction;
					yield return new CodeInstruction(OpCodes.Call, exclude);
					continue;
				}
				yield return instruction;
			}
			if (sites != 1)
			{
				throw new InvalidOperationException($"Expected one native ingredient exclusion check, found {sites}.");
			}
		}

		private static bool Excluded(List<Item> exclusions, Item item, RecipeItem line) =>
			exclusions.Contains(item) || CraftingContentsGuard.ShouldExclude(line, item);
	}

	[HarmonyPatch(typeof(RecipeItem), nameof(RecipeItem.DoesUseItemType))]
	internal static class IngredientFilterPatch
	{
		private static void Postfix(RecipeItem __instance, Item item, ref bool __result) => __result = __result && !CraftingContentsGuard.ShouldExclude(__instance, item);
	}

	[HarmonyPatch(typeof(Recipe), "get_visible")]
	internal static class RecipeVisibilityPatch
	{
		internal static void Postfix(Recipe __instance, ref bool __result)
		{
			if (__instance is IModRecipeAccess access)
			{
				__result = access.Enabled && (access.AlwaysVisible || __result);
			}
		}
	}

	[HarmonyPatch(typeof(Recipes), nameof(Recipes.RandomRecipeIndex))]
	internal static class BlueprintPoolPatch
	{
		internal static bool Eligible(Recipe row) =>
			row.result.id != "mercscarf" && row is not IModRecipeAccess { Enabled: false } and not IModRecipeAccess { ExcludeFromRandomBlueprints: true };

		private static void Postfix(ref int __result)
		{
			var table = Recipes.recipes;
			if (Eligible(table[__result]))
			{
				return;
			}

			var count = 0;
			foreach (var row in table)
			{
				if (Eligible(row))
				{
					count++;
				}
			}

			// The native table always has ordinary recipes. Sample once among eligible
			// rows, even when a mod supplies many more excluded rows than native ones.
			var choice = Random.Range(0, count);
			for (var i = 0; i < table.Count; i++)
			{
				if (Eligible(table[i]) && choice-- == 0)
				{
					__result = i;
					return;
				}
			}
		}
	}

	[HarmonyPatch(typeof(Recipe), "TryMake")]
	internal static class RecipeTryMakePatch
	{
		internal static bool Prefix(Recipe __instance, out object? __state)
		{
			if (__instance is IModRecipeAccess { Enabled: false })
			{
				__state = null;
				return false;
			}

			__state = PatchBridge.Impl?.OnCraftBegin(__instance);
			return true;
		}

		private static void Postfix(object? __state)
		{
			PatchBridge.Impl?.OnCraftEnd(__state);
			// The craft changed the inventory (products consumed/created) — the
			// character snapshot baseline must re-report. PickUpItem does NOT
			// fire OnInventoryChanged (only SwapSlots/SwitchHands/WearWearable
			// do), so the coordinator's suppression would silently stale the
			// baseline without this.
			if (__state != null)
			{
				PatchBridge.Impl?.OnInventoryChanged();
			}
		}
	}

	[HarmonyPatch(typeof(Body), "CombineItems")]
	internal static class BodyCombinePatch
	{
		/// <summary>
		/// The owner's replay of a remote combine is NOT a local craft operation: it runs
		/// inside a RemoteApply scope, and its facts travel through that intent's own
		/// authoritative re-report (the applier's immediate inventory report). Committing
		/// the craft report here would put an operation the local player never made into
		/// the operation trace and onto the wire as a second report channel for one
		/// intent. The check asks the scope CHAIN (<c>CallContext.IsWithin</c>), not the
		/// innermost origin: the begin call pushes a Craft scope on top of the caller's
		/// origin, and a query that reads only the innermost origin stops seeing the
		/// RemoteApply exactly there (batch `20261002-c` row 4 is the same masking in the
		/// SetBlock hook). The check itself sits before the begin call, so the craft is
		/// never opened for a replay at all.
		/// </summary>
		private static bool IsRemoteApply => CallContext.IsWithin(CallContext.Origin.RemoteApply);

		private static void Prefix(Body __instance, Item it1, Item it2, out object? __state) =>
			__state = IsRemoteApply || RemoteDragProxyQuery.IsProxy(it1) || RemoteDragProxyQuery.IsProxy(it2)
				? null : PatchBridge.Impl?.OnCombineBegin(__instance, it1, it2);

		private static void Postfix(object? __state)
		{
			PatchBridge.Impl?.OnCombineEnd(__state);
			if (__state != null)
			{
				PatchBridge.Impl?.OnInventoryChanged(); // the ammo/mag left the inventory
			}
		}
	}

	/// <summary>
	/// The transfer UI confirmed — the terminal event of the interactive
	/// liquid-transfer (no scope: an overweight target's UnloadItem is a
	/// genuine world fact, its drop report fires naturally).
	/// </summary>
	[HarmonyPatch(typeof(LiquidTransfer), "Finish")]
	internal static class LiquidTransferFinishPatch
	{
		private static bool Prefix(LiquidTransfer __instance) => RemoteLiquidTransferPanel.AllowFinish(__instance);

		private static void Postfix(LiquidTransfer __instance, bool __runOriginal)
		{
			if (__runOriginal && __instance.transferTo != null && __instance.transferFrom != null) // Unity objects — ==
			{
				PatchBridge.Impl?.OnLiquidTransferFinished(__instance.transferTo, __instance.transferFrom);
			}
		}
	}

	[HarmonyPatch(typeof(LiquidTransfer), "Update")]
	internal static class LiquidTransferUpdatePatch
	{
		private static bool Prefix(LiquidTransfer __instance) => RemoteLiquidTransferPanel.AllowUpdate(__instance);
	}
}
