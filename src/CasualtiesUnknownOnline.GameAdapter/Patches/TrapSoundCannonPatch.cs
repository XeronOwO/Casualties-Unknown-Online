using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Relay one nearby warning and the shared spent flag. Each local charge
/// finishes its own line-of-sight, water and injury checks. The challenge
/// hides only the real cannon's visual warning, never Body's hallucination.
/// </summary>
[HarmonyPatch(typeof(SoundCannon), "Update")]
internal static class TrapSoundCannonPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var warn = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.WarnSoundCannon));
		var call = code.Single(op => op.Calls(warn));
		call.opcode = OpCodes.Call;
		call.operand = AccessTools.Method(typeof(TrapSoundCannonPatch), nameof(Warn));
		var play = AccessTools.Method(typeof(Sound), nameof(Sound.Play),
			[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform), typeof(float), typeof(float), typeof(bool), typeof(bool)]);
		var charge = code.Single(op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "sonarcharge"));
		var site = code.FindIndex(code.IndexOf(charge), op => op.Calls(play));
		code[site].operand = AccessTools.Method(typeof(TrapSoundCannonPatch), nameof(PlayCharge));
		code.Insert(site, new CodeInstruction(OpCodes.Ldarg_0));
		return code;
	}

	private static AudioSource? PlayCharge(string clip, Vector2 position, bool twoDimensional, bool pitchShift,
		Transform follow, float volume, float pitch, bool noReverb, bool ignoreMixer, SoundCannon cannon)
	{
		if (PatchBridge.Impl is { IsSessionActive: true } bridge)
		{
			if (!SoundCannonCue.TryHear(cannon))
			{
				return null;
			}
			bridge.OnTrapTriggered(EntityEventKind.SoundCannonCharging, position, 0);
		}

		return Sound.Play(clip, position, twoDimensional, pitchShift, follow, volume, pitch, noReverb, ignoreMixer);
	}

	private static void Warn(PlayerCamera camera, Vector2 position)
	{
		if (!RunChallenges.Enabled(RunChallenges.HideCannonCue))
		{
			camera.WarnSoundCannon(position);
		}
	}

	private static void Prefix(bool ___spent, out bool __state) => __state = ___spent;

	private static void Postfix(SoundCannon __instance, bool ___spent, bool __state)
	{
		if (__state || !___spent)
		{
			return; // not the false → true transition
		}

		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.SoundCannonFired, __instance.transform.position, 0);
	}
}
