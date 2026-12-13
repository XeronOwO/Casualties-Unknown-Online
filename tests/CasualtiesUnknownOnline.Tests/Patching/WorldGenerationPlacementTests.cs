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
using LayerModifier = GameRef::LayerModifier;
using NativeWorld = GameRef::WorldGeneration;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public sealed class WorldGenerationPlacementTests
{
	private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
	private static readonly Type Height = Adapter("WorldGen.GeneratedTrapHeight");
	private static readonly Type Draw = Adapter("WorldGen.LayerModifierApplyPatch");

	[Fact]
	public void Draw_ResolvesBothHitAndMissBeforeNativeInitializationActivationAndBanner()
	{
		var code = Transpile(nameof(NativeWorld.ApplyLayerModifiers), Draw);
		Assert.Equal(3, code.Count(op => op.operand is MethodInfo { Name: "PickRandom" }));
		Assert.Equal(2, code.Count(op => op.LoadsField(typeof(NativeWorld).GetField("biomeDepth"))));
		Assert.Contains(code, op => op.LoadsField(typeof(NativeWorld).GetField("isMercRun")));
		Assert.Contains(code, op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "layermodifierchance"));
		var miss = Assert.Single(code.Where(op => op.opcode == OpCodes.Bge_Un));
		var resolve = Assert.Single(code.Where(op => op.Calls(Draw.GetMethod("Resolve", Static))));
		var before = code.IndexOf(resolve) - 1;
		Assert.Equal(OpCodes.Ldloc_0, code[before].opcode);
		Assert.Contains((Label)miss.operand, code[before].labels);
		Assert.Equal(OpCodes.Ldnull, code[0].opcode);
		Assert.Equal(OpCodes.Stloc_0, code[1].opcode);
		Assert.Contains((Label)code[before + 4].operand, code[^1].labels);
		Assert.True(code[before + 7].Calls(typeof(LayerModifier).GetMethod("Initialize")));
		Assert.Equal(["active", "layerPrefix", "layerDescription"], code.Where(op => op.opcode == OpCodes.Stfld)
			.Select(op => ((FieldInfo)op.operand).Name));
	}

	[Fact]
	public void Placement_UsesOneCapturedHeightAndKeepsTheNativeFiveUnitMargin()
	{
		var code = Transpile(nameof(NativeWorld.DistributeEntities), Adapter("Patches.WorldGenPlacementProbePatch"));
		var read = Assert.Single(code.Where(op => op.Calls(Height.GetMethod("Read", Static))));
		var index = code.IndexOf(read);
		Assert.Equal(5f, code[index + 1].operand);
		Assert.Equal(OpCodes.Sub, code[index + 2].opcode);
	}

	[Fact]
	public void Placement_ReplayRetainsOnlyTheFirstPlacementOfThisBodyAndGeneration()
	{
		var body = (Body)RuntimeHelpers.GetUninitializedObject(typeof(Body));
		var world = (NativeWorld)RuntimeHelpers.GetUninitializedObject(typeof(NativeWorld));
		var other = RuntimeHelpers.GetUninitializedObject(typeof(Body));
		try
		{
			Capture("Begin");
			Capture("NotePlacedBody", body, 492f);
			Capture("NotePlacedBody", body, 12f);
			Assert.Null(Capture("SpawnY", other));
			Capture("End", true);
			var modifier = new PlacementModifier(body);
			Capture("ReplayModifier", modifier, world);
			Assert.Equal(492f, modifier.HeightRead);
			Assert.False((bool)Height.GetField("_replaying", Static)!.GetValue(null)!);
			Capture("Begin");
			Assert.Null(Capture("SpawnY", body));
			Capture("NotePlacedBody", body, 34f);
			Capture("End", false);
			Assert.Null(Capture("SpawnY", body));
		}
		finally
		{
			Capture("End", false);
		}
	}

	private sealed class PlacementModifier(Body body) : LayerModifier(0)
	{
		internal float? HeightRead { get; private set; }
		public override void Initialize(NativeWorld world) => HeightRead = (float?)Capture("Read", body);
		public override void Disable(NativeWorld world) { }
	}

	private static object? Capture(string name, params object[] args) => Height.GetMethod(name, Static)!.Invoke(null, args);

	private static Type Adapter(string name) => GameAssemblyHost.Adapter.GetType("CasualtiesUnknownOnline.GameAdapter." + name, true)!;

	private static List<CodeInstruction> Transpile(string methodName, Type patch)
	{
		var method = typeof(NativeWorld).GetMethod(methodName)!;
		var generator = new DynamicMethod(method.Name, method.ReturnType,
			[typeof(NativeWorld), .. method.GetParameters().Select(p => p.ParameterType)]).GetILGenerator();
		var instructions = PatchProcessor.GetOriginalInstructions(method, generator);
		var transpiler = patch.GetMethod("Transpiler", Static)!;
		return ((IEnumerable<CodeInstruction>)transpiler.Invoke(null, patch == Draw ? [instructions, generator] : [instructions])!).ToList();
	}
}
