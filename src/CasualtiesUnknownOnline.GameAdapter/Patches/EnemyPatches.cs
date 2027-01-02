using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Enemy-freeze patches: a guest-side enemy marked with
/// <see cref="RemoteEnemyDriver"/> must not simulate its AI, physics or attack
/// side effects — its position/rotation/health come from the host's snapshot.
/// Spider collision callbacks are skipped on the frozen copy too, which is what
/// keeps a guest's attack to exactly ONE apply path: the bite it judges from the
/// host's announcement (EnemyAttackMsg → EnemyCombatReplay), never a local
/// native collision racing it. A frozen copy's crystal is equally inert:
/// CrystalEnemy.Lunge has one caller (its Update) and that Update is skipped here.
/// Each enemy AI script's Update/FixedUpdate is skipped when the marker is
/// present (the same pattern as BodyPatches for the player render clones). The
/// enemy-script patch count per game method is locked by PatchContractTests: a
/// new enemy AI script with an Update/FixedUpdate fails the contract until a
/// freeze patch is added.
///
/// Scope note: these are the MOVING animals (physics/AI-driven position —
/// SpiderHandler.cs:114-133, CrystalEnemy.cs:169-191). Static traps that also
/// carry BuildingEntity (GrabberPlant, ScrapEater) are event-synced by their
/// own Trap* patches and are NOT frozen here.
/// </summary>
internal static class EnemyPatches
{
	[HarmonyPatch(typeof(SpiderHandler), "Update")]
	internal static class SpiderHandlerUpdatePatch
	{
		private static bool Prefix(SpiderHandler __instance) => __instance.GetComponentInParent<RemoteEnemyDriver>() == null;
	}

	[HarmonyPatch(typeof(SpiderHandler), "FixedUpdate")]
	internal static class SpiderHandlerFixedUpdatePatch
	{
		private static bool Prefix(SpiderHandler __instance) => __instance.GetComponentInParent<RemoteEnemyDriver>() == null;
	}

	// Colliders can touch newly instantiated chunks before the roster has been bound.
	private static bool CanCollide(SpiderHandler spider) =>
		(PatchBridge.Impl?.IsSessionActive != true || !HarmonyTraverse.IsGenerating())
		&& spider.GetComponentInParent<RemoteEnemyDriver>() == null;

	[HarmonyPatch(typeof(SpiderHandler), "OnCollisionStay2D")]
	internal static class SpiderHandlerCollisionStayPatch
	{
		private static bool Prefix(SpiderHandler __instance) => CanCollide(__instance);
	}

	[HarmonyPatch(typeof(SpiderHandler), "OnCollisionEnter2D")]
	internal static class SpiderHandlerCollisionEnterPatch
	{
		private static bool Prefix(SpiderHandler __instance) => CanCollide(__instance);
	}

	// The native getter falls back to the local body when no clone is in
	// range. In flight that fallback must not restart pursuit or a lunge.
	private static bool HasCrystalTarget(CrystalEnemy crystal)
	{
		if (!NoClipFlight.Active)
		{
			return true;
		}

		var target = PlayerCamera.main.body;
		PatchBridge.EnemyCombat?.OnCrystalEnemyBodyResolved(crystal, ref target);
		return !NoClipFlight.Owns(target);
	}

	[HarmonyPatch(typeof(CrystalEnemy), "get_close")]
	internal static class CrystalInRangePatch
	{
		private static void Postfix(CrystalEnemy __instance, ref bool __result)
		{
			__result = __result && HasCrystalTarget(__instance);
		}
	}

	[HarmonyPatch(typeof(CrystalEnemy), "Update")]
	internal static class CrystalEnemyUpdatePatch
	{
		private static bool Prefix(CrystalEnemy __instance, out (int Theme, float Time)? __state)
		{
			__state = null;
			var replica = __instance.GetComponentInParent<RemoteEnemyDriver>() != null;
			var camera = PlayerCamera.main;
			if (PatchBridge.Impl is not { IsSessionActive: true, IsWaitingForReady: false }
				|| camera == null || camera.body == null || WorldGeneration.world == null || WorldGeneration.world.generatingWorld)
			{
				return !replica;
			}

			const float range = EnemyCombatPolicy.CrystalCloseRange;
			var delta = (Vector2)(__instance.transform.position - camera.body.transform.position);
			var nearby = !NoClipFlight.Active && delta.sqrMagnitude < range * range;
			if (replica && nearby)
			{
				// The guest skips native AI. Refresh only the native local cue.
				camera.currentThreatTheme = WorldGeneration.world.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial ? 17 : 18;
				camera.threatMusicTime = 2f;
			}
			else if (!replica && !nearby)
			{
				// CrystalEnemy.close tests the host's chosen target, which
				// can be another player across the world.
				__state = (camera.currentThreatTheme, camera.threatMusicTime);
			}

			return !replica;
		}

		private static void Postfix((int Theme, float Time)? __state)
		{
			if (__state is { } previous && PlayerCamera.main is { } camera)
			{
				camera.currentThreatTheme = previous.Theme;
				camera.threatMusicTime = previous.Time;
			}
		}
	}

	[HarmonyPatch(typeof(CrystalEnemy), "FixedUpdate")]
	internal static class CrystalEnemyFixedUpdatePatch
	{
		private static bool Prefix(CrystalEnemy __instance) =>
			__instance.GetComponentInParent<RemoteEnemyDriver>() == null && HasCrystalTarget(__instance);
	}
}
