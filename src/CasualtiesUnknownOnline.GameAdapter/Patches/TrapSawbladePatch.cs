using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class TrapSawbladePatch
{
	private readonly record struct Impact(BuildingEntity Blade, float Before, SawContact Contact, Item? Item);

	[HarmonyPatch(typeof(SawbladeScript), "OnCollisionEnter2D")]
	private static class Enter
	{
		private static bool Prefix(SawbladeScript __instance, Collision2D collision, out Impact? __state)
		{
			__state = null;
			if (PatchBridge.Impl is not { IsSessionActive: true } session)
			{
				return true;
			}
			if (!HarmonyTraverse.HasLiveWorld)
			{
				return false;
			}

			var other = collision.gameObject;
			var player = Utils.GetBody(other, out var body);
			if (player ? !CaptureScopeGuard.IsOwnBody(body) : !session.IsHostMode)
			{
				return false;
			}

			Item? item = null;
			if (!player && other.TryGetComponent<Item>(out var loose))
			{
				if (ItemWorldSync.IsDisplayProxy(loose) || !ItemWorldSync.IsStandaloneWorldItem(loose))
				{
					return false;
				}
				item = loose;
			}
			else if (!player && (!other.TryGetComponent<BuildingEntity>(out var target) || !target.animal))
			{
				return true;
			}

			var blade = __instance.GetComponent<BuildingEntity>();
			__state = new Impact(blade, blade.health, player ? SawContact.Body : SawContact.World, item);
			return true;
		}

		private static void Postfix(Impact? __state, bool __runOriginal)
		{
			if (!__runOriginal || __state is not { } hit || !(hit.Before > hit.Blade.health))
			{
				return;
			}
			PatchBridge.Impl?.OnBuildingEntityDamaged(hit.Blade, hit.Before - hit.Blade.health, playHitSound: false, contact: hit.Contact);
			if (hit.Item != null) // Unity object — ==
			{
				PatchBridge.WorldItemSimulation?.ReportWorldItemHit(hit.Item);
			}
		}
	}

	[HarmonyPatch(typeof(SawbladeScript), "OnCollisionStay2D")]
	private static class Stay
	{
		private static bool Prefix(Collision2D collision, out (BuildingEntity Entity, float Before)? __state)
		{
			__state = null;
			if (PatchBridge.Impl is not { IsSessionActive: true } session)
			{
				return true;
			}
			if (!session.IsHostMode || !HarmonyTraverse.HasLiveWorld)
			{
				return false;
			}
			// Wildlife already travels by roster id. A point lookup here could hit the blade itself.
			if (collision.gameObject.TryGetComponent<BuildingEntity>(out var target) && !target.animal)
			{
				__state = (target, target.health);
			}
			return true;
		}

		private static void Postfix((BuildingEntity Entity, float Before)? __state, bool __runOriginal)
		{
			if (__runOriginal && __state is { } hit && hit.Before > hit.Entity.health)
			{
				PatchBridge.Impl?.OnBuildingEntityDamaged(hit.Entity, hit.Before - hit.Entity.health, playHitSound: false);
			}
		}
	}
}
