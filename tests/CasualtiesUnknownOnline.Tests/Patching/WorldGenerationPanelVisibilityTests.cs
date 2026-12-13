extern alias GameRef;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class WorldGenerationPanelVisibilityTests : IDisposable
{
	private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
	private static readonly Type Patch = GameAssemblyHost.Adapter.GetType(
		"CasualtiesUnknownOnline.GameAdapter.Patches.WorldGenerationPanelVisibilityPatch", throwOnError: true)!;
	private static readonly Type World = GameAssemblyHost.Game.GetType("WorldGeneration", throwOnError: true)!;
	private static readonly Type Body = GameAssemblyHost.Game.GetType("Body", throwOnError: true)!;

	public void Dispose() => Reset();

	[Fact]
	public void Update_RedirectsBothPanelEdgesButKeepsTheNativeMovementAndAchievementChecks()
	{
		var update = World.GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic)!;
		// Let CoreCLR declare the locals: MonoMod's fallback tries to construct abstract LocalBuilder.
		var generator = new DynamicMethod(update.Name, update.ReturnType, [World]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(update, generator);
		var code = ((IEnumerable<CodeInstruction>)Patch.GetMethod("Transpiler", Static)!.Invoke(null, [original])!).ToList();

		Assert.DoesNotContain(code, op => op.LoadsField(World.GetField("savePanel")));
		Assert.Equal(["NativePanelActive", "SetNativePanelActive", "NativePanelActive", "SetNativePanelActive"],
			code.Select(op => op.operand).OfType<MethodInfo>().Where(method => method.DeclaringType == Patch).Select(method => method.Name));
		Assert.Contains(code, op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "allowlayerendmovement"));
		Assert.Contains(code, op => op.opcode == OpCodes.Stfld && Equals(op.operand, Body.GetField("forceWalk")));
		Assert.Contains(code, op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "LIGHTFOOTED"));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Arrival_IsIndependentOfAnAlreadyOpenHostPanelOrAHiddenGuestPanel(bool host)
	{
		var world = NewWorld();
		var body = LivingBody();
		var panelVisible = host && LayerPanelVisibility.ShouldShow(2, 1, 0.5f);
		Assert.Equal(host, panelVisible);
		Assert.False(Arrival(world, body) ?? panelVisible);
		Arrival(world, body, true);
		Assert.True(Arrival(world, body) ?? panelVisible);
		Assert.True(Arrival(world, body) ?? !panelVisible);
		Arrival(world, body, false);
		Assert.False(Arrival(world, body) ?? panelVisible);
	}

	[Fact]
	public void Arrival_DoesNotSurviveBodyWorldDepthOrSessionChanges()
	{
		var world = NewWorld();
		var body = LivingBody();
		Arrival(world, body, true);
		Assert.False(Arrival(world, LivingBody()));
		Assert.False(Arrival(world, body));
		Arrival(world, body, true);
		Assert.False(Arrival(NewWorld(), body));
		Arrival(world, body, true);
		World.GetField("biomeDepth")!.SetValue(world, 1);
		Assert.False(Arrival(world, body));
		Arrival(world, body, true);
		Reset();
		Assert.False(Arrival(world, body));
	}

	[Theory]
	[InlineData("brainHealth", 0f)]
	[InlineData("generatingWorld", true)]
	[InlineData("instantiatingWorld", true)]
	[InlineData("biomeOverride", "Tutorial")]
	[InlineData("biomeDepth", 9)]
	[InlineData("biomeDepth", 10)]
	[InlineData("biomeDepth", 11)]
	public void IneligibleWorldOrBody_UsesTheRealPanelAndRearmsArrival(string field, object value)
	{
		var world = NewWorld();
		var body = LivingBody();
		Arrival(world, body, true);
		var target = field == "brainHealth" ? body : world;
		var member = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
		var before = member.GetValue(target);
		member.SetValue(target, value is string name ? Enum.Parse(member.FieldType, name) : value);
		Assert.Null(Arrival(world, body));
		member.SetValue(target, before);
		Assert.False(Arrival(world, body));
	}

	private static void Reset() => Patch.GetMethod("Reset", Static)!.Invoke(null, null);

	private static bool? Arrival(object world, object body, bool? write = null) =>
		(bool?)Patch.GetMethod("LocalArrival", Static)!.Invoke(null, [world, body, write]);

	private static object NewWorld()
	{
		var world = RuntimeHelpers.GetUninitializedObject(World);
		// worldExists checks the array length, not the tilemaps. No Unity objects need to be instantiated.
		World.GetField("chunks", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(world, new GameRef::UnityEngine.Tilemaps.Tilemap[1, 1]);
		return world;
	}

	private static object LivingBody()
	{
		var body = RuntimeHelpers.GetUninitializedObject(Body);
		Body.GetField("brainHealth")!.SetValue(body, 100f);
		return body;
	}
}
