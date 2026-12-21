using System.Collections.Generic;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(PlayerCamera), "LastStandSequence", MethodType.Enumerator)]
internal static class PlayerCameraLastStandTimeScalePatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		PlayerCameraScriptedTimeScalePatches.MarkReset(instructions);
}
