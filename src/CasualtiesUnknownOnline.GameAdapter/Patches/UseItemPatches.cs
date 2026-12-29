using System;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Item-use hooks: the two entry points that execute a use action
/// (ItemStats.useAction) — UseItemInHand (the LMB click on the hand item,
/// Body.cs:2449) and UseItem (the radial-menu drag and recipe consumption,
/// Body.cs:2475). Both report the remaining state or leave the final removal
/// to native destruction. The report fires only when the use action actually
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
		private static bool Prefix(Body __instance, out UseState __state)
		{
			var hand = __instance.handSlot;
			var item = __instance.HoldingItem(hand) ? __instance.GetItem(hand) : null;
			return Begin(__instance, item, inHand: true, out __state);
		}

		private static void Postfix(UseState __state) => __state.Report();
	}

	[HarmonyPatch(typeof(Body), "UseItem")]
	internal static class UseItemPatch
	{
		[ThreadStatic]
		internal static Item? Current;

		private static bool Prefix(Body __instance, Item item, out (UseState Use, Item? Previous) __state)
		{
			var run = Begin(__instance, item, inHand: false, out var use);
			__state = (use, Current);
			Current = use.Tool;
			return run;
		}

		private static void Postfix((UseState Use, Item? Previous) __state) => __state.Use.Report();

		private static void Finalizer((UseState Use, Item? Previous) __state) => Current = __state.Previous;
	}

	private static bool Begin(Body body, Item? item, bool inHand, out UseState state)
	{
		state = default;
		if (item == null || !item.Stats.usable || (inHand && (!body.conscious || !item.Stats.usableWithLMB))
			|| RemoteDragProxyQuery.IsProxy(item))
		{
			return true;
		}

		if (HandleScanner(body, item))
		{
			return false;
		}

		// The held-button loop invokes the delegate even during cooldown.
		// Always run it. Only an unchanged, bound automatic tool can skip a report.
		var before = item.Stats.autoAttack && PatchBridge.Impl?.IsSessionActive == true && item.GetComponent<BlueprintScript>() == null
			? ItemStateCodec.CaptureDigest(item, ItemStateCodec.SlotOf(item))
			: null;
		state = new UseState(item, before);
		return true;
	}

	private readonly record struct UseState(Item? Tool, CharacterItemMsg? Before)
	{
		internal void Report()
		{
			if (Tool == null) // Unity object, the native action may have destroyed it.
			{
				return;
			}

			if (Before != null && ItemStateEquality.UnchangedAutomaticUse(Before, ItemStateCodec.CaptureDigest(Tool, ItemStateCodec.SlotOf(Tool))))
			{
				return;
			}

			PatchBridge.Impl?.OnItemUsed(Tool);
		}
	}

	private static bool HandleScanner(Body body, Item item) =>
		item.id == "nanotechscanner" && PatchBridge.Ending?.HandleMercenaryScanner(body, item) == true;
}
