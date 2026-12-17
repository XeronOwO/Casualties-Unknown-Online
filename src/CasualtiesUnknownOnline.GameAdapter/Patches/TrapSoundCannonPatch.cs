using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Sound cannon → SoundCannonFired (one-shot): the 5 s charge finished and
/// spent flipped (SoundCannon.cs — the deafening blast hits the LOCAL player's
/// UI on the triggering side; the peers' copies must also stop charging and
/// mark spent). Only the real cannon's warning is optional, never Body's hallucination.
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
		return code;
	}

	private static void Warn(PlayerCamera camera, Vector2 position)
	{
		if (!RunChallenges.Enabled(RunChallenges.HideCannonCue))
		{
			camera.WarnSoundCannon(position);
		}
	}

	private static void Prefix(SoundCannon __instance, out bool __state) =>
		__state = Traverse.Create(__instance).Field("spent").GetValue<bool>();

	private static void Postfix(SoundCannon __instance, bool __state)
	{
		if (__state || !Traverse.Create(__instance).Field("spent").GetValue<bool>())
		{
			return; // not the false → true transition
		}

		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.SoundCannonFired, __instance.transform.position, 0);
	}
}
