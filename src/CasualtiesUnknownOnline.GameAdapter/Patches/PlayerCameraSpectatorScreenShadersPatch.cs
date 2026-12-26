using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Only shader reads follow the spectator's target. Never lend a clone to the gameplay camera.</summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleScreenShaders")]
internal static class PlayerCameraSpectatorScreenShadersPatch
{
	// Neither a sleeping viewer nor the last followed body should tint a clean view.
	// Preserve world fog, the surface fade and the player's brightness setting.
	private static bool Prefix(PlayerCamera __instance)
	{
		if (!SpectatorPresentationGate.IsActive || SpectatorPresentationGate.EffectBody != null)
		{
			return true;
		}

		var world = WorldGeneration.world;
		var position = __instance.transform.position;
		var screen = __instance.mainScreenPass;
		foreach (var key in ClearScreen)
		{
			screen.SetFloat(key, 0f);
		}
		screen.SetFloat("_BloodAmount", 1f);
		screen.SetFloat("_Stamina", 1f);
		screen.SetFloat("_Consciousness", 1f - world.fogAmount);
		screen.SetFloat("_BrightMult", world.biomeDepth == 0 ? Mathf.Clamp01(world.timeSinceFinishedGeneration * 0.16f - 0.2f) : 1f);
		screen.SetFloat("_SaturationMult", 1f);
		screen.SetFloat("_Brightness", PlayerCamera.brightness);
		screen.SetFloat("_PosterizeSteps", 124f);
		screen.SetVector("_PlayerPos", position);
		foreach (var key in ClearBlur)
		{
			__instance.blurPass.SetFloat(key, 0f);
		}
		__instance.bonusPass.SetFloat("_Intensity", 0f);
		__instance.bonusPass.SetFloat("_Distort", 0f);
		__instance.bonusPass.SetFloat("_FlipScreen", 0f);
		__instance.damagePass.SetFloat("_EyeDamage", 0f);
		__instance.damagePass.SetFloat("_BrainDamage", 0f);
		__instance.damagePass.SetFloat("_Bloodloss", 0f);
		__instance.damagePass.SetFloat("_RadAmount", 0f);
		__instance.damagePass.SetVector("_Pos", position);
		world.fogMat.SetVector("_PlayerPos", position);
		return false;
	}

	private static readonly string[] ClearScreen =
	[
		"_Pain", "_LowOxyAmt", "_FrostAmount", "_OverheatAmount", "_BadFocusAmount",
		"_InsanityFX", "_Dirtyness", "_NightVisAmount",
	];
	private static readonly string[] ClearBlur =
	[
		"_BlurIntensity", "_HungerIntensity", "_DropletAmount", "_SicknessAmount", "_Insanity",
	];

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
		SpectatorPresentationGate.IsActive && SpectatorPresentationGate.EffectBody is { } watched ? watched : camera.body;
}
