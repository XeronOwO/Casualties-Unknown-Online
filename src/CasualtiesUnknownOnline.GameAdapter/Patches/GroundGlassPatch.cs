using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>All three retail contact branches destroy the shard directly, bypassing BuildingEntity.CheckDamage.</summary>
[HarmonyPatch(typeof(GroundGlass), "OnCollisionEnter2D")]
internal static class GroundGlassPatch
{
	private static bool Prefix(GroundGlass __instance, Collision2D collision, out BuildingEntity? __state)
	{
		__state = null;
		if (PatchBridge.Impl is not { IsSessionActive: true } || !collision.gameObject.TryGetComponent<Body>(out var body))
		{
			return true;
		}
		if (!CaptureScopeGuard.IsOwnBody(body))
		{
			return false;
		}
		if (__instance.transform.position.y < body.transform.position.y && CaptureScopeGuard.IsLocalPlayerBody(body))
		{
			__state = __instance.GetComponent<BuildingEntity>();
		}
		return true;
	}

	private static void Postfix(BuildingEntity? __state, bool __runOriginal)
	{
		if (__runOriginal && __state != null) // Unity defers Destroy until the end of the frame.
		{
			PatchBridge.GroundGlass?.OnGroundGlassConsumed(__state);
		}
	}
}
