using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class PlayerCameraScriptedTimeScalePatches
{
	internal static IEnumerable<CodeInstruction> MarkReset(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var setter = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.SetTimeScale));
		var call = code.Single(op => op.Calls(setter));
		call.opcode = OpCodes.Call;
		call.operand = AccessTools.Method(typeof(PlayerCameraScriptedTimeScalePatches), nameof(Reset));
		return code;
	}

	private static void Reset(PlayerCamera camera, PlayerCamera.SpeedType speed, bool switchSound, bool force)
	{
		using var scope = CallContext.Enter(CallContext.Origin.WorldTimeScriptedReset);
		camera.SetTimeScale(speed, switchSound, force);
	}
}
