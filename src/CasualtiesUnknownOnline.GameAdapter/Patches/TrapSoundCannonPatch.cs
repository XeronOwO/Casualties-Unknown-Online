using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Relay one nearby warning and the shared spent flag. Each local charge
/// finishes its own line-of-sight, water and injury checks.
/// </summary>
[HarmonyPatch(typeof(SoundCannon), "Update")]
internal static class TrapSoundCannonPatch
{
	// Mono can inline the small WarnSoundCannon setter in a caller. Gate the
	// shared timer just before the camera consumes it, regardless of its source.
	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.HandleLineOfSight))]
	internal static class Direction
	{
		private static void Prefix(ref float ___soundCannonWarnTime)
		{
			if (___soundCannonWarnTime > 0f && RunChallenges.Enabled(RunChallenges.HideCannonCue))
			{
				___soundCannonWarnTime = 0f;
			}
		}
	}

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
	{
		var code = instructions.ToList();
		var play = AccessTools.Method(typeof(Sound), nameof(Sound.Play),
			[typeof(string), typeof(Vector2), typeof(bool), typeof(bool), typeof(Transform), typeof(float), typeof(float), typeof(bool), typeof(bool)]);
		var charge = code.Single(op => op.opcode == OpCodes.Ldstr && Equals(op.operand, "sonarcharge"));
		var site = code.FindIndex(code.IndexOf(charge), op => op.Calls(play));
		// Skip both the tone and the matching arrow if a relay got here first.
		// Resume before the native charge clock so the local hit still resolves.
		var warn = AccessTools.Method(typeof(PlayerCamera), nameof(PlayerCamera.WarnSoundCannon));
		var warning = code.Single(op => op.Calls(warn));
		var resume = generator.DefineLabel();
		code[code.IndexOf(warning) + 1].labels.Add(resume);
		if (site < 0 || code.IndexOf(warning) <= site + 1 || code[site + 1].opcode != OpCodes.Pop)
		{
			throw new InvalidOperationException("Unexpected sound cannon warning sequence.");
		}
		code[site + 1].opcode = OpCodes.Brfalse;
		code[site + 1].operand = resume;
		code[site].operand = AccessTools.Method(typeof(TrapSoundCannonPatch), nameof(PlayCharge));
		code.Insert(site, new CodeInstruction(OpCodes.Ldarg_0));
		return code;
	}

	private static bool PlayCharge(string clip, Vector2 position, bool twoDimensional, bool pitchShift,
		Transform follow, float volume, float pitch, bool noReverb, bool ignoreMixer, SoundCannon cannon)
	{
		if (PatchBridge.Impl is { IsSessionActive: true } bridge)
		{
			if (!SoundCannonCue.TryHear(cannon))
			{
				return false;
			}
			bridge.OnTrapTriggered(EntityEventKind.SoundCannonCharging, position, 0);
		}

		Sound.Play(clip, position, twoDimensional, pitchShift, follow, volume, pitch, noReverb, ignoreMixer);
		return true;
	}

	private static bool Prefix(bool ___spent, ref bool ___charging, ref float ___chargeTime, out bool __state)
	{
		__state = ___spent;
		if (!NoClipFlight.Active)
		{
			return true;
		}

		// A shot targets the body on this client. Cancel its wind-up without
		// consuming the shared trap or carrying a near-complete shot into landing.
		___charging = false;
		___chargeTime = 0f;
		return false;
	}

	private static void Postfix(SoundCannon __instance, bool ___spent, bool __state)
	{
		if (__state || !___spent)
		{
			return; // not the false → true transition
		}

		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.SoundCannonFired, __instance.transform.position, 0);
	}
}
