using System.Collections.Generic;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(PlayerCamera), "FlashBrain", MethodType.Enumerator)]
internal static class PlayerCameraBrainFlashTimeScalePatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		PlayerCameraScriptedTimeScalePatches.MarkReset(instructions);
}
