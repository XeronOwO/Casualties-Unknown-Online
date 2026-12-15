using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class OpenablePatchTests
{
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
