extern alias GameRef;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Xunit;
using Body = GameRef::Body;
using NativeWorld = GameRef::WorldGeneration;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public sealed class WorldGenerationPlacementTests
{
	private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
	private static readonly Type Height = Adapter("WorldGen.GeneratedTrapHeight");
	private static readonly Type Draw = Adapter("WorldGen.LayerModifierApplyPatch");

	[Theory]
	[InlineData(0, false)]
	[InlineData(1, false)]
	[InlineData(2, true)]
	public void DryKeepsPoolsOnlyForTheNativeExemption(int character, bool keep)
	{
		var preserve = (bool)Draw.GetMethod("DuneKeepsLiquids", Static)!.Invoke(null, [character])!;
		Assert.Equal(keep, preserve);
		byte[,] grid = { { 0, 1 }, { 6, 4 } };
		Draw.GetMethod("ApplyDry", Static)!.Invoke(null, [grid, preserve]);
		Assert.Equal(keep ? new byte[] { 0, 1, 6, 4 } : new byte[4], grid.Cast<byte>());

		var previousCamera = GameRef::PlayerCamera.main;
		var previousManager = GameRef::FluidManager.main;
		try
		{
			var camera = (GameRef::PlayerCamera)RuntimeHelpers.GetUninitializedObject(typeof(GameRef::PlayerCamera));
			camera.body = (Body)RuntimeHelpers.GetUninitializedObject(typeof(Body));
			camera.body.charType = character;
			GameRef::PlayerCamera.main = camera;
			var manager = (GameRef::FluidManager)RuntimeHelpers.GetUninitializedObject(typeof(GameRef::FluidManager));
			manager.fluid = new byte[,] { { 0, 1 }, { 6, 4 } };
			GameRef::FluidManager.main = manager;
			new GameRef::DryModifier(6).Initialize(null!);
			Assert.Equal(manager.fluid.Cast<byte>(), grid.Cast<byte>());
		}
		finally
		{
			GameRef::PlayerCamera.main = previousCamera;
			GameRef::FluidManager.main = previousManager;
		}
	}

	[Fact]
	public void Draw_ResolvesBothHitAndMissBeforeNativeInitializationActivationAndBanner()
	{
		var code = Transpile(nameof(NativeWorld.ApplyLayerModifiers), Draw);
		Assert.Equal(3, code.Count(op => op.operand is MethodInfo { Name: "PickRandom" }));
		Assert.Equal(2, code.Count(op => op.LoadsField(typeof(NativeWorld).GetField("biomeDepth"))));
		Assert.Contains(code, op => op.LoadsField(typeof(NativeWorld).GetField("isMercRun")));
		Assert.Contains(code, op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "layermodifierchance"));
		var miss = Assert.Single(code.Where(op => op.opcode == OpCodes.Bge_Un));
		var resolve = Assert.Single(code.Where(op => op.Calls(Draw.GetMethod("ResolveAndInitialize", Static))));
		var before = code.IndexOf(resolve) - 2;
		Assert.Equal(OpCodes.Ldloc_0, code[before].opcode);
		Assert.Contains((Label)miss.operand, code[before].labels);
		Assert.Equal(OpCodes.Ldnull, code[0].opcode);
		Assert.Equal(OpCodes.Stloc_0, code[1].opcode);
		Assert.Equal(OpCodes.Ldarg_0, code[before + 1].opcode);
		Assert.Equal(OpCodes.Stloc_0, code[before + 3].opcode);
		Assert.Equal(OpCodes.Brfalse, code[before + 5].opcode);
		Assert.Contains((Label)code[before + 5].operand, code[^1].labels);
		Assert.Equal(["active", "layerPrefix", "layerDescription"], code.Where(op => op.opcode == OpCodes.Stfld)
			.Select(op => ((FieldInfo)op.operand).Name));
	}

	[Theory]
	[InlineData(nameof(NativeWorld.DistributeEntities), "Patches.WorldGenPlacementProbePatch")]
	[InlineData(nameof(NativeWorld.DistributeMiniBarrels), "Patches.WorldGenPlacementProbePatch+BarrelHeightPatch")]
	public void Placement_UsesOneCapturedHeightAndKeepsTheNativeFiveUnitMargin(string method, string patch)
	{
		var code = Transpile(method, Adapter(patch));
		var read = Assert.Single(code.Where(op => op.Calls(Height.GetMethod("Read", Static))));
		var index = code.IndexOf(read);
		Assert.Equal(5f, code[index + 1].operand);
		Assert.Equal(OpCodes.Sub, code[index + 2].opcode);
	}

	[Fact]
	public void Inventory_VerifiesTheInstalledIteratorAndOrdinaryPlacementMethods()
	{
		var installed = Adapter("Patches.PatchInventory").GetMethod("InstalledMethod", Static)!;
		var placement = Adapter("Patches.WorldGenPlacementProbePatch");
		var direct = Adapter("Patches.WorldGenPlacementProbePatch+DirectPlacementPatch");
		var distribute = AccessTools.Method(typeof(NativeWorld), nameof(NativeWorld.DistributeEntities));
		var iterator = AccessTools.Method(typeof(NativeWorld), "WorldPlaceEntities");
		Assert.Equal(distribute, installed.Invoke(null, [placement.GetCustomAttribute<HarmonyPatch>()!.info, distribute]));
		Assert.Equal(AccessTools.EnumeratorMoveNext(iterator), installed.Invoke(null, [direct.GetCustomAttribute<HarmonyPatch>()!.info, iterator]));
	}

	[Fact]
	public void DirectPlacement_UsesTheSameSpawnHeightAcrossEveryBiomeAndRetainsNativeMargins()
	{
		var iterator = AccessTools.Method(typeof(NativeWorld), "WorldPlaceEntities");
		var moveNext = AccessTools.EnumeratorMoveNext(iterator);
		var code = Transpile(moveNext, Adapter("Patches.WorldGenPlacementProbePatch+DirectPlacementPatch"));
		var margins = new List<float>();
		foreach (var read in code.Where(op => op.Calls(Height.GetMethod("Read", Static))))
		{
			var index = code.IndexOf(read);
			margins.Add(Assert.IsType<float>(code[index + 1].operand));
			Assert.Equal(OpCodes.Sub, code[index + 2].opcode);
		}
		Assert.Equal([5f, 5f, 5f, 100f, 5f, 5f, 5f], margins);
	}

	[Fact]
	public void TheAscentWreckBelongsToTheLayerButTheOrdinaryRidersPodIsStillSharedAtRuntime()
	{
		var iterator = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(NativeWorld), "FinishWorldGeneration"));
		var patch = Adapter("Patches.WorldGenPlacementProbePatch+AscentWreck");
		var code = Transpile(iterator, patch);
		var placed = Assert.Single(code.Where(op => op.Calls(patch.GetMethod("Mark", Static))));
		var at = code.IndexOf(placed);
		Assert.Equal(OpCodes.Dup, code[at - 1].opcode);
		Assert.Equal("Create", ((MethodInfo)code[at - 2].operand).Name);
		Assert.Equal("highpowereddrillpodbroken", code.Take(at).Last(op => op.opcode == OpCodes.Ldstr).operand);
		Assert.Equal(OpCodes.Pop, code[at + 1].opcode);
		Assert.Contains(code.Take(at), op => Equals(op.operand, "drillpodbroken"));
	}

	[Fact]
	public void ElderPlacement_CapturesOnlyTheNativeSpawnAndGuardsOnlyItsExcavation()
	{
		var iterator = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(NativeWorld), "WorldPlaceEntities"));
		var placement = Transpile(iterator, Adapter("Patches.WorldGenPlacementProbePatch+DirectPlacementPatch"));
		var placed = Assert.Single(placement.Where(op => op.Calls(Adapter("WorldGen.GeneratedElders").GetMethod("Placed", Static))));
		var at = placement.IndexOf(placed);
		Assert.Equal(OpCodes.Dup, placement[at - 1].opcode);
		Assert.Equal("Instantiate", ((MethodInfo)placement[at - 2].operand).Name);
		Assert.Equal("thornbackelder", placement.Take(at).Last(op => op.opcode == OpCodes.Ldstr).operand);
		Assert.Equal(OpCodes.Pop, placement[at + 1].opcode);

		var patch = Adapter("Patches.WorldGenPlacementProbePatch+ElderStartPatch");
		var start = Transpile(AccessTools.Method(typeof(GameRef::ElderThornbackBehaviour), "Start"), patch);
		var guarded = Assert.Single(start.Where(op => op.Calls(patch.GetMethod("ClearSpawn", Static))));
		Assert.Equal(OpCodes.Ldarg_0, start[start.IndexOf(guarded) - 1].opcode);
		Assert.Contains(start.Take(start.IndexOf(guarded)), op => op.operand is MethodInfo { Name: "set_sharedMaterial" });
		Assert.DoesNotContain(start, op => op.Calls(typeof(NativeWorld).GetMethod("GenerateBlockCircle")));
	}

	[Fact]
	public void Placement_RetainsOnlyTheFirstPlacementDuringThisGeneration()
	{
		var body = (Body)RuntimeHelpers.GetUninitializedObject(typeof(Body));
		var other = RuntimeHelpers.GetUninitializedObject(typeof(Body));
		try
		{
			Capture("Begin");
			Capture("NotePlacedBody", body, 492f);
			Capture("NotePlacedBody", body, 12f);
			Assert.Null(Capture("SpawnY", other));
			Assert.Equal(492f, Capture("Read", body));
			Capture("End");
			Assert.Null(Capture("SpawnY", body));
			Capture("Begin");
			Assert.Null(Capture("SpawnY", body));
			Capture("NotePlacedBody", body, 34f);
			Capture("End");
			Assert.Null(Capture("SpawnY", body));
		}
		finally
		{
			Capture("End");
		}
	}

	private static object? Capture(string name, params object[] args) => Height.GetMethod(name, Static)!.Invoke(null, args);

	private static Type Adapter(string name) => GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter." + name, true)!;

	private static List<CodeInstruction> Transpile(string methodName, Type patch) =>
		Transpile(typeof(NativeWorld).GetMethod(methodName)!, patch);

	private static List<CodeInstruction> Transpile(MethodInfo method, Type patch)
	{
		var generator = new DynamicMethod(method.Name, method.ReturnType,
			[method.DeclaringType!, .. method.GetParameters().Select(p => p.ParameterType)]).GetILGenerator();
		var instructions = PatchProcessor.GetOriginalInstructions(method, generator);
		var transpiler = patch.GetMethod("Transpiler", Static)!;
		return ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, patch == Draw ? [instructions, generator] : [instructions])!).ToList();
	}
}
