using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using HarmonyLib;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Patching;

[Trait("Category", "Integration")]
[Collection(GameAssemblyCollection.Name)]
public class SleepRecoveryPatchTests
{
	[Fact]
	public void OnlySleepEnergyAndTheSleepMoodStepAreReplaced()
	{
		var body = GameAssemblyHost.Game.GetType("Body", throwOnError: true)!;
		var entry = AccessTools.Method(body, "HandleBody");
		var generator = new DynamicMethod(entry.Name, entry.ReturnType, [body, entry.GetParameters()[0].ParameterType]).GetILGenerator();
		var original = PatchProcessor.GetOriginalInstructions(entry, generator);
		var originalQuality = AccessTools.Method(body, "SleepQualityToRegen");
		var happiness = AccessTools.Field(body, "happiness");
		var math = AccessTools.TypeByName("UnityEngine.Mathf");
		var move = AccessTools.Method(math, "MoveTowards");
		var step = Enumerable.Range(0, original.Count - 1).Single(i => original[i].Calls(move) && original[i + 1].StoresField(happiness));
		var quality = original.FindIndex(op => op.Calls(originalQuality));
		Assert.InRange(quality, 1, step - 1);
		var before = original.Select(op => (op.opcode, op.operand)).ToArray();

		var patch = typeof(BodyNapPatch.EnergyRecoveryPatch);
		var transpile = AccessTools.Method(patch, "Transpiler");
		var code = ((IEnumerable<CodeInstruction>)transpile.Invoke(null, [original])!).ToList();

		Assert.True(code[quality].Calls(AccessTools.Method(patch, "Recovery")));
		Assert.Equal(OpCodes.Ldarg_0, code[step].opcode);
		Assert.True(code[step + 1].Calls(AccessTools.Method(patch, "MoodRecovery")));
		var after = code.Select(op => (op.opcode, op.operand)).ToArray();
		Assert.Equal(before[..quality], after[..quality]);
		Assert.Equal(before[(quality + 1)..step], after[(quality + 1)..step]);
		Assert.Equal(before[(step + 1)..], after[(step + 2)..]);
	}
}
