using CasualtiesUnknownOnline.Runtime.Protocol;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Native collision handling owns the cooldown and the player's injury. Only a
/// real health loss produces a silent building report and a gore sound event.
/// </summary>
[HarmonyPatch(typeof(CactusScript), "OnCollisionStay2D")]
internal static class TrapCactusPatch
{
	private static bool Prefix(CactusScript __instance, Collision2D collision, out float? __state)
	{
		__state = null;
		if (PatchBridge.Impl is not { IsSessionActive: true } || !Utils.GetBody(collision.gameObject, out var body))
		{
			return true;
		}

		if (!CaptureScopeGuard.IsOwnBody(body))
		{
			return false;
		}

		var entity = __instance.GetComponent<BuildingEntity>();
		if (entity != null) // Unity object — ==
		{
			__state = entity.health;
		}

		return true;
	}

	private static void Postfix(CactusScript __instance, float? __state)
	{
		if (__state is not { } before)
		{
			return;
		}

		var entity = __instance.GetComponent<BuildingEntity>();
		if (entity == null || !(before > entity.health)) // Unity object — ==
		{
			return;
		}

		PatchBridge.Impl?.OnBuildingEntityDamaged(entity, before - entity.health, playHitSound: false);
		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.CactusHit, __instance.transform.position, 0);
	}
}
