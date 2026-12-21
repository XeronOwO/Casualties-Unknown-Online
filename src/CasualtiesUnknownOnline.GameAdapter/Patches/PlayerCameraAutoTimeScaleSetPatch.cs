using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.AutoTimeScaleSet))]
internal static class PlayerCameraAutoTimeScaleSetPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		MarkSpeedControls(instructions, expectedCalls: 1);

	// Scope only the call itself. Wrapping HandleInput would also change the origin of
	// inventory, movement and combat calls that must remain ordinary local actions.
	internal static IEnumerable<CodeInstruction> MarkSpeedControls(IEnumerable<CodeInstruction> instructions, int expectedCalls)
	{
		var code = instructions.ToList();
		var setter = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.SetTimeScale));
		var calls = code.FindAll(op => op.Calls(setter));
		if (calls.Count != expectedCalls)
		{
			throw new InvalidOperationException($"Expected {expectedCalls} native speed calls, found {calls.Count}.");
		}

		foreach (var call in calls)
		{
			call.opcode = OpCodes.Call;
			call.operand = AccessTools.Method(typeof(PlayerCameraAutoTimeScaleSetPatch), nameof(FromControl));
		}

		return code;
	}

	private static void FromControl(PlayerCamera camera, PlayerCamera.SpeedType speed, bool switchSound, bool force)
	{
		// HandleInput also resets on movement and has an editor-only slow motion key.
		if (!switchSound || force || speed is not (PlayerCamera.SpeedType.Normal or PlayerCamera.SpeedType.Fast or PlayerCamera.SpeedType.SuperFast))
		{
			camera.SetTimeScale(speed, switchSound, force);
			return;
		}

		using var scope = CallContext.Enter(CallContext.Origin.WorldTimeControl);
		camera.SetTimeScale(speed, switchSound, force);
	}
}
