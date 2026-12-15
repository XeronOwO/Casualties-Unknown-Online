using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The body owner resolves a limb launch. Only host physics launches loose
/// objects, whose motion already travels on the ordinary world stream.
/// </summary>
[HarmonyPatch(typeof(JumpPadScript), "OnCollisionEnter2D")]
internal static class TrapJumpPadPatch
{
	private static bool Prefix(JumpPadScript __instance, Collision2D collision, out byte? __state)
	{
		__state = null;
		if (PatchBridge.Impl is not { IsSessionActive: true } session || !TrapStateActions.JumpPadReady(__instance))
		{
			return true;
		}

		if (collision.gameObject.TryGetComponent<Body>(out var body))
		{
			return CaptureScopeGuard.IsOwnBody(body); // Native ragdoll only. The subsequent limb collision launches.
		}

		if (collision.gameObject.TryGetComponent<Limb>(out var limb))
		{
			__state = 0;
			return CaptureScopeGuard.IsOwnBody(limb.body);
		}

		__state = 1;
		return session.IsHostMode;
	}

	private static void Postfix(JumpPadScript __instance, byte? __state, bool __runOriginal)
	{
		if (__runOriginal && __state is byte launch && !TrapStateActions.JumpPadReady(__instance))
		{
			PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.JumpPadLaunched, __instance.transform.position, launch);
		}
	}
}
