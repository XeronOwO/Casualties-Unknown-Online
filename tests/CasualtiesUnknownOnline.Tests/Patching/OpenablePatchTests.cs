using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class OpenablePatchTests
{
	[Fact]
	public void BothKeypadButtonsKeepTheNativeSoundAndReportItOnce()
	{
		var entry = GameAssemblyHost.Game.GetType("KeypadMinigame", throwOnError: true)!.GetMethod("CheckCasts")!;
		var generator = new DynamicMethod(entry.Name, entry.ReturnType, [entry.DeclaringType!]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(entry, generator);
		var code = OpenablePatches.KeypadTonePatch.Transpiler(original).ToList();
		var report = AccessTools.Method(typeof(OpenablePatches.KeypadTonePatch), "Report");
		var reports = code.FindAll(op => op.Calls(report));
		Assert.Equal(2, reports.Count);
		foreach (var call in reports)
		{
			var index = code.IndexOf(call);
			Assert.Equal(OpCodes.Ldarg_0, code[index - 1].opcode);
			Assert.Equal(OpCodes.Dup, code[index - 2].opcode);
			Assert.Equal("Play", Assert.IsAssignableFrom<MethodInfo>(code[index - 3].operand).Name);
		}
	}

	[Theory]
	[InlineData("beep0", 0)]
	[InlineData("beep9", 9)]
	[InlineData("beep", null)]
	[InlineData("beep10", null)]
	[InlineData("beepA", null)]
	[InlineData("tick0", null)]
	public void OnlyTheNativeKeypadClipsRepresentATone(string clip, int? expected) =>
		Assert.Equal(expected, OpenablePatches.KeypadTonePatch.Decode(clip));

	[Theory]
	[InlineData("Openable", "OnUse")]
	[InlineData("KeypadMinigame", "Update")]
	[InlineData("LockpingMinigame", "Update")]
	public void OnlyNativeSuccessReportsTheOpen(string type, string method)
	{
		var game = GameAssemblyHost.Game;
		var entry = game.GetType(type, throwOnError: true)!.GetMethod(method)!;
		var setter = game.GetType("BuildingEntity", throwOnError: true)!.GetProperty("health")!.SetMethod!;
		var generator = new DynamicMethod(method, entry.ReturnType, [entry.DeclaringType!]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(entry, generator);
		var index = original.FindIndex(op => op.Calls(setter));
		Assert.True(index > 0);
		Assert.Equal(OpCodes.Ldc_R4, original[index - 1].opcode);
		Assert.Equal(0f, original[index - 1].operand);
		var code = OpenablePatches.RedirectOpen(original).ToList();
		Assert.True(code[index].Calls(AccessTools.Method(typeof(OpenablePatches), "Open")));
		Assert.DoesNotContain(code, op => op.Calls(setter));
	}
}
