using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Keep the native challenge grant for new characters, including a first join on a later layer.</summary>
[HarmonyPatch(typeof(WorldGeneration), "Start")]
internal static class WorldGenerationChallengePatch
{
	// The depth test controls all five starting effects. Let the game perform the whole
	// block once for a new body, never over the skills, limbs or medicine of a saved one.
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = new List<CodeInstruction>(instructions);
		var depth = AccessTools.Field(typeof(WorldGeneration), nameof(WorldGeneration.biomeDepth));
		var first = code.FindIndex(i => i.opcode == OpCodes.Ldstr && Equals(i.operand, "permanentaddiction"));
		if (first < 2 || !code[first - 2].LoadsField(depth)
			|| (code[first - 1].opcode != OpCodes.Brtrue && code[first - 1].opcode != OpCodes.Brtrue_S))
		{
			throw new InvalidOperationException("The native starting challenge guard changed.");
		}

		var guard = code[first - 2];
		guard.opcode = OpCodes.Call;
		guard.operand = AccessTools.Method(typeof(WorldGenerationChallengePatch), nameof(SkipStartingEffects));
		return code;
	}

	private static bool SkipStartingEffects(WorldGeneration world)
	{
		if (PatchBridge.WorldGen?.RestoringCharacter == true)
		{
			return true;
		}

		return PatchBridge.Impl?.IsSessionActive != true && world.biomeDepth != 0;
	}
}
