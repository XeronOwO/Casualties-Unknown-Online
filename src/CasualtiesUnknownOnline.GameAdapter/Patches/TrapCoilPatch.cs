using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Coil → CoilShocked (repeatable — the 30 s cooldown is the game's own gate):
/// Shock() ran (CoilScript.cs — zap + light + shake; the electric damage hits
/// the triggering side's limb). The event replays the visible state.
/// </summary>
[HarmonyPatch(typeof(CoilScript), "Shock")]
internal static class TrapCoilPatch
{
	private static bool Prefix(CoilScript __instance, Limb limb, out bool __state)
	{
		__state = __instance.cooldown <= 0f;
		return PatchBridge.Impl is not { IsSessionActive: true } || CaptureScopeGuard.IsOwnBody(limb.body);
	}

	private static void Postfix(CoilScript __instance, bool __state, bool __runOriginal)
	{
		if (__runOriginal && __state && __instance.cooldown > 0f)
		{
			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.CoilShocked, __instance.transform.position, 0);
		}
	}
}
