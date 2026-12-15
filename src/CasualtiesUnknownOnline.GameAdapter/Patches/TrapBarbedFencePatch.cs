using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Barbed fence → BarbedFenceHit (repeatable — the 10 s sound cooldown is the
/// game's own gate): a limb hit the fence (BarbedFence.cs — hitSprite + fence
/// sound + the local limb's damage). The damage happens on the triggering
/// side's limb; the event replays the visible state (hitSprite + sound).
/// </summary>
[HarmonyPatch(typeof(BarbedFence), "OnTriggerEnter2D")]
internal static class TrapBarbedFencePatch
{
	private static bool Prefix(BarbedFence __instance, Collider2D collision, out bool __state)
	{
		__state = false;
		if (PatchBridge.Impl is not { IsSessionActive: true } || !collision.TryGetComponent<Limb>(out var limb))
		{
			return true;
		}

		__state = TrapStateActions.FenceReady(__instance);
		return CaptureScopeGuard.IsOwnBody(limb.body);
	}

	private static void Postfix(BarbedFence __instance, bool __state, bool __runOriginal)
	{
		if (__runOriginal && __state && !TrapStateActions.FenceReady(__instance))
		{
			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.BarbedFenceHit, __instance.transform.position, 0);
		}
	}
}
