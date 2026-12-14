using CasualtiesUnknownOnline.GameAdapter.Items;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Pickup-feasibility gate for drag-drops (Body.cs:1441). Three parts:
/// 1. REFUSAL: a standing item object is never reachable by a local gesture. This
///    is the one gate the pickup, the ground wear and the recipe probe all pass
///    through, so the rule lives here — the disabled collider keeps such an
///    object out of the queries anyway, and this makes the refusal the rule
///    rather than an accident of the prefab.
/// 2. FIX: taking an item out of the OPEN container is always feasible — the
///    player explicitly opened its UI (they stand right next to it), and the
///    distance/line-of-sight check against the item's world position (inside
///    the ground container) otherwise refuses the takeout ("cannot take items
///    out of a ground container — picking it up first works").
/// 3. Report refusals only for explicit interactions. Recipe scans silently
///    check nearby items every frame, including items behind walls.
/// </summary>
[HarmonyPatch(typeof(Body), "DoPickupCheck")]
internal static class DoPickupCheckPatch
{
	private static bool Prefix(Item item, ref bool __result, out bool __state)
	{
		__state = StandingItems.Is(item);
		if (__state)
		{
			__result = false;
			return false;
		}

		var camera = PlayerCamera.main;
		if (camera != null && camera.currentContainer != null // Unity objects — ==; an open container UI
			&& item != null && item.ParentContainer() == camera.currentContainer)
		{
			__result = true; // the open UI already proved proximity — skip the world-space check
			return false;
		}

		return true;
	}

	private static void Postfix(Body __instance, Item item, bool noAlerts, bool __result, bool __state)
	{
		if (__result || noAlerts || PatchBridge.Impl is not { IsSessionActive: true } bridge)
		{
			return;
		}

		if (__state)
		{
			PatchBridge.ItemCategory?.ReportStandingItemGestureRefused(item, "DoPickupCheck");
			return;
		}

		// Match the native alert's collider centre and exemption for an endpoint inside ground.
		Vector2 origin = __instance.transform.position;
		Vector2 target = item.transform.parent ? item.transform.position : item.GetComponent<Collider2D>().bounds.center;
		var ground = LayerMask.GetMask("Ground");
		var blocked = Physics2D.Linecast(origin, target, ground) && !Physics2D.OverlapPoint(target, ground);
		bridge.OnPickupCheckFailed(item.id, Vector2.Distance(origin, item.transform.position), blocked);
	}
}
