using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Item-use hooks: the two entry points that execute a use action
/// (ItemStats.useAction) — UseItemInHand (the LMB click on the hand item,
/// Body.cs:2449) and UseItem (the radial-menu drag and recipe consumption,
/// Body.cs:2475). Both report the post-use digest so the host can validate and
/// correct the item's state; the report fires only when the use action ACTUALLY
/// ran (the prefix mirrors the caller's guard — UseItemInHand falls through to
/// an attack when the hand is not usable). A display proxy is never a local use:
/// the remote-view radial release makes the call against the owner's proxy and the
/// release window takes it before the body runs, so its hook must report nothing —
/// otherwise a host operating a guest's ring would state a use of an item it never
/// touched (and stamp an instance id on a proxy while doing it).
/// </summary>
internal static class UseItemPatches
{
	[HarmonyPatch(typeof(Body), "UseItemInHand")]
	internal static class UseItemInHandPatch
	{
		// Mirror the guard clauses of UseItemInHand (Body.cs:2449-2456): the
		// else branch is an attack, not a use. __state carries the item so the
		// postfix never re-reads the hand (a consumable may be gone by then).
		private static bool Prefix(Body __instance, out Item? __state)
		{
			var hand = __instance.handSlot;
			var item = __instance.HoldingItem(hand) ? __instance.GetItem(hand) : null;
			__state = item != null && __instance.conscious && item.Stats.usable && item.Stats.usableWithLMB
				&& !RemoteDragProxyQuery.IsProxy(item)
				? item
				: null; // Unity object — == (a destroyed item is not managed-null)
			if (__state != null && HandleScanner(__instance, __state))
			{
				__state = null;
				return false;
			}
			return true;
		}

		private static void Postfix(Item? __state)
		{
			if (__state != null) // Unity object — ==
			{
				PatchBridge.Impl?.OnItemUsed(__state);
			}
		}
	}

	[HarmonyPatch(typeof(Body), "UseItem")]
	internal static class UseItemPatch
	{
		private static bool Prefix(Body __instance, Item item, out bool __state)
		{
			__state = item.Stats.usable && !RemoteDragProxyQuery.IsProxy(item);
			if (__state && HandleScanner(__instance, item))
			{
				__state = false;
				return false;
			}
			return true;
		}

		private static void Postfix(Item item, bool __state)
		{
			if (__state && item != null) // Unity object — ==
			{
				PatchBridge.Impl?.OnItemUsed(item);
			}
		}
	}

	private static bool HandleScanner(Body body, Item item) =>
		item.id == "nanotechscanner" && PatchBridge.Ending?.HandleMercenaryScanner(body, item) == true;
}
