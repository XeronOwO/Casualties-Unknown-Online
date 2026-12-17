using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// A BuildingEntity started — thin adapter to EntitySpawnSync: inside world
/// generation the entity is deterministic (nothing to do); outside it in a
/// session it is a runtime creation (the spawn command) and gets reported so
/// the peers create the same entity at the same place. The entity-event
/// channel's position-keyed identity then holds for it too.
/// </summary>
[HarmonyPatch(typeof(BuildingEntity), "Start")]
internal static class BuildingEntityStartPatch
{
	private static void Postfix(BuildingEntity __instance)
	{
		if (__instance.id is "jumppad" or "landmine" or "gunmine" or "sawblade" or "barbedwirefence"
			&& RunChallenges.Enabled(RunChallenges.ConcealedTraps)
			&& __instance.TryGetComponent<SpriteRenderer>(out var sprite) && sprite.sortingLayerID == 0)
		{
			sprite.sortingOrder = CoveredOrder(__instance.id, sprite.sortingOrder);
		}

		if (GeneratedBuildingMount.HasStablePlacement(__instance))
		{
			GeneratedBuildingMount.PositionOf(__instance);
		}

		PatchBridge.Impl?.OnEntityInstantiated(__instance);
		if (__instance.id == "drillpod")
		{
			PatchBridge.LayerAdvance?.OnOrdinaryPodBuildingStarted(__instance);
		}
	}

	// Cross only the cover at 250 (bushes and bodies) or 5 (sand vines). Background objects,
	// nested indicators, other traps and scenery retain their own orders.
	internal static int CoveredOrder(string id, int order) => (id, order) switch
	{
		("jumppad" or "landmine" or "gunmine" or "sawblade", 251) => 249,
		("barbedwirefence", 20) => 4,
		_ => order,
	};
}
