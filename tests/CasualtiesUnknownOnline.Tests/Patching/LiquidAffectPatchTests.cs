using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class LiquidAffectPatchTests
{
	[Fact]
	public void OnlyTheLavaCardiacCheckFollowsTheLimbsOwner()
	{
		var affect = GameAssemblyHost.Game.GetType("LiquidAffect", throwOnError: true)!;
		var limb = GameAssemblyHost.Game.GetType("Limb", throwOnError: true)!;
		var body = GameAssemblyHost.Game.GetType("Body", throwOnError: true)!;
		var entry = AccessTools.Method(affect, "FixedUpdate");
		var generator = new DynamicMethod(entry.Name, entry.ReturnType, [affect]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(entry, generator);
		var arrest = AccessTools.PropertyGetter(body, "inCardiacArrest");
		var index = original.FindIndex(op => op.Calls(arrest));
		Assert.True(index > 0 && original[index - 1].LoadsField(AccessTools.Field(affect, "body")));
		var before = original.Select(op => (op.opcode, op.operand)).ToArray();

		var code = LiquidAffectPatches.LiquidAffectFixedUpdatePatch.Transpiler(original).ToList();

		Assert.True(code[index - 1].LoadsField(AccessTools.Field(affect, "limb")));
		Assert.True(code[index].LoadsField(AccessTools.Field(limb, "body")));
		Assert.True(code[index + 1].Calls(arrest));
		var after = code.Select(op => (op.opcode, op.operand)).ToArray();
		Assert.Equal(before[..(index - 1)], after[..(index - 1)]);
		Assert.Equal(before[index..], after[(index + 1)..]);
	}
}
