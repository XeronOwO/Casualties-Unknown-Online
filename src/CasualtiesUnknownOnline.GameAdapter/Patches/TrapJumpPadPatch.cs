using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Jump pad → JumpPadLaunched (repeatable — the 15 s cooldown is the game's
/// own gate): a limb landed and the pad launched it (JumpPadScript.cs — light
/// flash + jumppad sound + shake; the launch itself hits the triggering side's
/// limbs). The event replays the visible state.
/// </summary>
[HarmonyPatch(typeof(JumpPadScript), "OnCollisionEnter2D")]
internal static class TrapJumpPadPatch
{
	private static bool Prefix(JumpPadScript __instance, Collision2D collision, out bool __state)
	{
		__state = false;
		if (PatchBridge.Impl is not { IsSessionActive: true } || !collision.gameObject.TryGetComponent<Limb>(out var limb))
		{
			return true;
		}

		__state = TrapStateActions.JumpPadReady(__instance);
		return CaptureScopeGuard.IsOwnBody(limb.body);
	}

	private static void Postfix(JumpPadScript __instance, bool __state, bool __runOriginal)
	{
		if (__runOriginal && __state && !TrapStateActions.JumpPadReady(__instance))
		{
			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.JumpPadLaunched, __instance.transform.position, 0);
		}
	}
}
