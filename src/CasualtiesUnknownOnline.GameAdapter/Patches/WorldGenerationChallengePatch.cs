using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Keep the native challenge grant for new characters, including a first join on a later layer.</summary>
[HarmonyPatch(typeof(WorldGeneration), "Start")]
internal static class WorldGenerationChallengePatch
{
	// Only this read grants a carried item before generation. The run setting itself stays intact.
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var read = AccessTools.Method(typeof(WorldGeneration), nameof(WorldGeneration.GetRunSettingBool));
		var challenge = false;
		var sites = 0;
		foreach (var instruction in instructions)
		{
			if (challenge && instruction.Calls(read))
			{
				instruction.operand = AccessTools.Method(typeof(WorldGenerationChallengePatch), nameof(GrantOnEntry));
				sites++;
			}
			challenge = instruction.opcode == OpCodes.Ldstr && Equals(instruction.operand, "permanentaddiction");
			yield return instruction;
		}

		if (sites != 1)
		{
			throw new InvalidOperationException($"Expected one native addiction grant, found {sites}.");
		}
	}

	private static bool GrantOnEntry(string name) => WorldGeneration.GetRunSettingBool(name)
		&& PatchBridge.WorldGen?.RestoringCharacter != true;
}
