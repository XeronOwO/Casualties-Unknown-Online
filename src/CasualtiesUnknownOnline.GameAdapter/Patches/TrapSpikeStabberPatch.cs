using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Spikestabber → SpikeStabbed: the one-shot Stab() ran (SpikeStabberScript.cs:
/// 49-55 — activated + the SpikeStab anim; the CheckStab frame callback then
/// hurts whoever stands above). Pure observation; the event makes the peers'
/// copies stab too (their local real bodies get the CheckStab treatment).
/// </summary>
[HarmonyPatch(typeof(SpikeStabberScript), "Stab")]
internal static class TrapSpikeStabberPatch
{
	[HarmonyPatch(typeof(SpikeStabberScript), "OnTriggerEnter2D")]
	internal static class Contact
	{
		private static bool Prefix(Collider2D collision, out Item? __state)
		{
			__state = null;
			if (PatchBridge.Impl is not { } session)
			{
				return true;
			}
			if (!HarmonyTraverse.HasLiveWorld || session.IsWaitingForReady)
			{
				return false;
			}
			if (Utils.GetBody(collision.gameObject, out var body))
			{
				return CaptureScopeGuard.IsOwnBody(body);
			}
			if (session.IsSessionActive && !session.IsHostMode)
			{
				return false;
			}
			if (collision.TryGetComponent<Item>(out var item))
			{
				if (ItemWorldSync.IsDisplayProxy(item) || !ItemWorldSync.IsStandaloneWorldItem(item) || ItemInstanceId.Read(item) == 0)
				{
					return false;
				}
				__state = item.condition > 0f ? item : null;
			}
			return true;
		}

		private static void Postfix(Item? __state, bool __runOriginal)
		{
			if (__runOriginal && __state != null && __state.condition <= 0f)
			{
				PatchBridge.WorldItemSimulation?.ReportWorldItemHit(__state);
			}
		}
	}

	private static void Postfix(SpikeStabberScript __instance) =>
		PatchBridge.Impl?.OnTrapTriggered(EntityEventKind.SpikeStabbed, __instance.transform.position, 0);
}
