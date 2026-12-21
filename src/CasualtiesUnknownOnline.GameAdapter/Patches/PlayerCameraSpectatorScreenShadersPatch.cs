using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Only shader reads follow the spectator's target. Never lend a clone to the gameplay camera.</summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleScreenShaders")]
internal static class PlayerCameraSpectatorScreenShadersPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var body = AccessTools.Field(typeof(PlayerCamera), nameof(PlayerCamera.body));
		var select = AccessTools.Method(typeof(PlayerCameraSpectatorScreenShadersPatch), nameof(ShaderBody));
		var found = false;
		foreach (var code in instructions)
		{
			if (code.opcode == OpCodes.Ldfld && Equals(code.operand, body))
			{
				// Reuse the camera already on the stack, preserving labels and exception blocks.
				code.opcode = OpCodes.Call;
				code.operand = select;
				found = true;
			}

			yield return code;
		}

		if (!found)
		{
			throw new InvalidOperationException("The screen shader no longer reads the player's body.");
		}
	}

	private static Body ShaderBody(PlayerCamera camera) =>
		SpectatorPresentationGate.IsActive && SpectatorPresentationGate.HudBody is { } watched ? watched : camera.body;
}
