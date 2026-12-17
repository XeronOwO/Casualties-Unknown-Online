using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.Runtime.Protocol;
using UnityEngine;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Retail hits on Stay, knockdown on the standing body's Enter. Only a real health
/// loss produces a silent building report and a gore sound event.
/// </summary>
[HarmonyPatch(typeof(CactusScript), "OnCollisionStay2D")]
internal static class TrapCactusPatch
{
	// The cactus no longer has an Enter callback. Use the other side of the same collision;
	// the resulting ragdoll's individual limb contacts must not inflict another knockdown.
	[HarmonyPatch(typeof(Body), "OnCollisionEnter2D")]
	internal static class BodyContact
	{
		private static void Postfix(Body __instance, Collision2D collision)
		{
			if (!RunChallenges.Enabled(RunChallenges.CactusKnockdown)
				|| !collision.gameObject.TryGetComponent<CactusScript>(out var cactus)
				|| !CaptureScopeGuard.IsLocalPlayerBody(__instance))
			{
				return;
			}

			var entity = cactus.GetComponent<BuildingEntity>();
			var before = entity.health;
			__instance.shock = 30f;
			var away = (__instance.transform.position - cactus.transform.position).normalized;
			__instance.SetVelocity(Vector2.Lerp(__instance.rb.velocity, away * 15f, 0.6f));
			var limb = __instance.limbs.PickRandom();
			limb.pain += 30f;
			limb.skinHealth -= 10f;
			limb.bleedAmount += 2f;
			__instance.DoGoreSound();
			entity.health -= 30f;
			if (PatchBridge.Impl is { IsSessionActive: true })
			{
				Report(entity, before);
			}
		}
	}

	private static bool Prefix(CactusScript __instance, Collision2D collision, out float? __state)
	{
		__state = null;
		if (RunChallenges.Enabled(RunChallenges.CactusKnockdown))
		{
			return false;
		}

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

		Report(__instance.GetComponent<BuildingEntity>(), before);
	}

	private static void Report(BuildingEntity entity, float before)
	{
		if (entity == null || !(before > entity.health)) // Unity object — ==
		{
			return;
		}

		PatchBridge.Impl?.OnBuildingEntityDamaged(entity, before - entity.health, playHitSound: false);
		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.CactusHit, entity.transform.position, 0);
	}
}
