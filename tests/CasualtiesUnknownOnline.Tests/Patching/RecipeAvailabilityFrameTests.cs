extern alias GameRef;

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Microsoft.Extensions.Logging.Abstractions;
using GameObject = GameRef::UnityEngine.GameObject;
using UITooltip = GameRef::UITooltip;
using Xunit;
using PlayerCamera = GameRef::PlayerCamera;
using Recipe = GameRef::Recipe;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Collection(GameAssemblyCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecipeAvailabilityFrameTests
{
	private sealed class Policy : IModRecipeAccess
	{
		public bool Enabled { get; set; }
		public bool AlwaysVisible { get; set; }
		public bool ExcludeFromRandomBlueprints { get; set; }
		public bool StartsCrafted => false;
	}

	[Fact]
	public void DisabledRecipesCannotBeSelectedFromBlueprintsOrCraftedByStaleClicks()
	{
		var policy = new Policy { AlwaysVisible = true };
		var row = new ModGameRecipe(policy) { result = new GameRef::RecipeResult { id = "wire" } };
		row.Refresh(NullLogger.Instance);
		var visible = true;
		CraftingPatches.RecipeVisibilityPatch.Postfix(row, ref visible);
		Assert.False(visible);
		Assert.False(CraftingPatches.BlueprintPoolPatch.Eligible(row));
		Assert.False(CraftingPatches.RecipeTryMakePatch.Prefix(row, out var state));
		Assert.Null(state);

		policy.Enabled = true;
		policy.ExcludeFromRandomBlueprints = true;
		row.Refresh(NullLogger.Instance);
		CraftingPatches.RecipeVisibilityPatch.Postfix(row, ref visible);
		Assert.True(visible);
		Assert.False(CraftingPatches.BlueprintPoolPatch.Eligible(row));

		policy.AlwaysVisible = false;
		policy.ExcludeFromRandomBlueprints = false;
		row.Refresh(NullLogger.Instance);
		visible = false;
		CraftingPatches.RecipeVisibilityPatch.Postfix(row, ref visible);
		Assert.False(visible);
		Assert.True(CraftingPatches.BlueprintPoolPatch.Eligible(row));
		row.result.id = "mercscarf";
		Assert.False(CraftingPatches.BlueprintPoolPatch.Eligible(row));
	}

	[Fact]
	public void BindsTheClickedRecipeToTheRowBeingAdded()
	{
		var method = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.RefreshRecipeList));
		var generator = new DynamicMethod(method.Name, method.ReturnType, [typeof(PlayerCamera)]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(method, generator);
		var code = CraftingPatches.RecipeFramePatch.Transpiler(original, generator).ToList();

		Assert.Single(code, op => op.LoadsField(AccessTools.Field(typeof(PlayerCamera), nameof(PlayerCamera.clearerRecipes))));
		var index = code.FindIndex(op => op.LoadsField(AccessTools.Field(typeof(Recipe), nameof(Recipe.index))));
		var add = code.FindIndex(op => op.Calls(AccessTools.Method(typeof(List<GameObject>), nameof(List<GameObject>.Add))));
		var create = code.FindIndex(op => op.Calls(AccessTools.Method(typeof(RecipeRowPool), nameof(RecipeRowPool.CreateOrReuse))));
		var tooltip = code.FindIndex(op => op.Calls(AccessTools.Method(typeof(RecipeRowPool), nameof(RecipeRowPool.GetOrAddTooltip))));
		Assert.True(index >= 2 && add > index + 3);
		Assert.True(create >= 0 && tooltip > create && add > tooltip);
		Assert.True(CraftingPatches.RecipeFramePatch.RowPoolingReady);
		Assert.Equal(OpCodes.Dup, code[index - 2].opcode);
		Assert.Equal(OpCodes.Stloc, code[index - 1].opcode);
		Assert.Equal(OpCodes.Dup, code[add - 3].opcode);
		Assert.Equal(OpCodes.Ldloc, code[add - 2].opcode);
		Assert.Same(code[index - 1].operand, code[add - 2].operand);
		Assert.True(code[add - 1].Calls(AccessTools.Method(typeof(RecipeAvailabilityFrame), nameof(RecipeAvailabilityFrame.Bind))));
		var search = code.FindIndex(op => op.Calls(AccessTools.Method(typeof(CraftingPatches.RecipeFramePatch), nameof(CraftingPatches.RecipeFramePatch.SearchCandidates))));
		Assert.InRange(search, 1, create - 1);
		Assert.Equal(OpCodes.Ldarg_0, code[search - 1].opcode);
		Assert.Equal(original.Count + 6, code.Count);
	}

	[Fact]
	public void MissingNativeTooltipSiteKeepsNativeRowLifecycle()
	{
		var method = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.RefreshRecipeList));
		var generator = new DynamicMethod(method.Name, method.ReturnType, [typeof(PlayerCamera)]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(method, generator)
			.Where(instruction => !IsTooltipFactory(instruction)).ToList();

		var code = CraftingPatches.RecipeFramePatch.Transpiler(original, generator).ToList();

		Assert.False(CraftingPatches.RecipeFramePatch.RowPoolingReady);
		Assert.Contains(code, IsNativeRecipeFactory);
		Assert.DoesNotContain(code, instruction => instruction.Calls(AccessTools.Method(typeof(RecipeRowPool), nameof(RecipeRowPool.CreateOrReuse))));
		Assert.Contains(code, instruction => instruction.Calls(AccessTools.Method(typeof(RecipeAvailabilityFrame), nameof(RecipeAvailabilityFrame.Bind))));
	}

	private static bool IsTooltipFactory(CodeInstruction instruction) => instruction.operand is MethodInfo method
		&& method.Name == "AddComponent" && method.IsGenericMethod
		&& method.GetGenericArguments()[0].FullName == typeof(UITooltip).FullName;

	private static bool IsNativeRecipeFactory(CodeInstruction instruction) => instruction.operand is MethodInfo method
		&& method.Name == "Create" && method.DeclaringType?.Name == "Utils"
		&& method.GetParameters().Length == 2;

	[Fact]
	public void AmbiguousOrReorderedSitesLeaveNativeListUntouched()
	{
		var generator = new DynamicMethod("row", typeof(void), []).GetILGenerator();
		var index = new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(Recipe), nameof(Recipe.index)));
		var add = new CodeInstruction(OpCodes.Callvirt, AccessTools.Method(typeof(List<GameObject>), nameof(List<GameObject>.Add)));
		foreach (var sites in new CodeInstruction[][] { [add, index], [index, index, add], [index, add, add], [add] })
		{
			Assert.Equal(sites, CraftingPatches.RecipeFramePatch.Transpiler(sites, generator));
		}
	}

	[Theory]
	[InlineData(true, true, 0.5f, 1f, 0.5f)]
	[InlineData(true, false, 0.5f, 0f, 0f)]
	[InlineData(false, true, 1f, 1f, 1f)]
	[InlineData(false, false, 0.3f, 0.3f, 0.3f)]
	public void UsesNativeFrameAndNameColors(bool contrast, bool ready, float red, float green, float blue)
	{
		var tint = RecipeAvailabilityFrame.Tint(contrast, ready);
		Assert.Equal((red, green, blue, 1f), (tint.r, tint.g, tint.b, tint.a));
	}
}
