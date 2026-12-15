using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Coil → CoilShocked (repeatable — the 30 s cooldown is the game's own gate):
/// Shock() ran (CoilScript.cs — zap + light + shake; the electric damage hits
/// the triggering side's limb). The event replays the visible state.
/// </summary>
internal static class TrapCoilPatch
{
	[HarmonyPatch(typeof(CoilScript), "OnWillRenderObject")]
	internal static class RenderPatch
	{
		private static bool Prefix(CoilScript __instance) => __instance.cooldown <= 0f
			|| !__instance.TryGetComponent<CoilCooldown>(out var clock) || !clock.enabled || clock.TakeFrame();
	}

	[HarmonyPatch(typeof(CoilScript), "Shock")]
	internal static class ShockPatch
	{
		private static bool Prefix(CoilScript __instance, Limb limb, out bool __state)
		{
			__state = PatchBridge.Impl is { IsSessionActive: true } && __instance.cooldown <= 0f;
			return !__state || CaptureScopeGuard.IsOwnBody(limb.body);
		}

		private static void Postfix(CoilScript __instance, bool __state, bool __runOriginal)
		{
			if (__runOriginal && __state && __instance.cooldown > 0f)
			{
				CoilCooldown.StartFor(__instance);
				PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.CoilShocked, __instance.transform.position, 0);
			}
		}
	}
}
