using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Keep the game's own jump timer, random impulse and sound on the host.</summary>
[HarmonyPatch(typeof(TechballScript), "Update")]
internal static class TechballMotionPatch
{
	private static bool Prefix(TechballScript __instance, Rigidbody2D ___rb, out Vector2? __state)
	{
		__state = null;
		if (PatchBridge.Impl is not { IsSessionActive: true } || PatchBridge.MovingHazards is not { } port)
		{
			return true;
		}
		if (!port.BeforeTechballUpdate(__instance))
		{
			return false;
		}

		__state = ___rb.velocity;
		return true;
	}

	private static void Postfix(TechballScript __instance, Rigidbody2D ___rb, Vector2? __state)
	{
		if (__state is { } before)
		{
			// The only native velocity write is the jump. Its impulse is 20 times the sound volume.
			var volume = Mathf.Clamp01((___rb.velocity - before).magnitude / 20f);
			PatchBridge.MovingHazards?.AfterTechballUpdate(__instance, volume);
		}
	}
}
