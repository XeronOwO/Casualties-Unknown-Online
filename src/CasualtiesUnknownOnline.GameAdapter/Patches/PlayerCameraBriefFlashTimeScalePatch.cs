using System.Collections.Generic;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(PlayerCamera), "FlashBrief", MethodType.Enumerator)]
internal static class PlayerCameraBriefFlashTimeScalePatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		PlayerCameraScriptedTimeScalePatches.MarkReset(instructions);
}
