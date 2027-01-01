using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Host clicks run natively. Guests request shared decisions before applying
/// personal effects. The host generates stock and publishes death drops.
/// </summary>
internal static class TraderPatches
{
	[HarmonyPatch(typeof(TraderScript), "OnWillRenderObject")]
	internal static class TraderRenderFluidPatch
	{
		// A second merchant rendered beside the open one must not take over the buttons.
		private static void Prefix(TraderScript __instance, out RenderState __state) =>
			__state = new RenderState(TraderAccess.OpenTrader(PlayerCamera.main), __instance.startedConvo, __instance.reputation);

		private static void Postfix(TraderScript __instance, RenderState __state)
		{
			var camera = PlayerCamera.main;
			TraderAccess.Restore(camera, __state.Selected);
			// First contact and waking can change prices inside this render callback,
			// after the player has already opened the panel. A bleeding visitor can
			// also receive a new offer without a change in reputation.
			if (__state.Selected == __instance && camera.tradeMenu.activeSelf
				&& (__instance.startedConvo != __state.Met || __instance.reputation != __state.Reputation))
			{
				__instance.UpdateScreen();
			}
		}

		private readonly record struct RenderState(TraderScript? Selected, bool Met, float Reputation);

		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var code = instructions.ToList();
			var stores = code.Where(instruction => instruction.opcode == OpCodes.Call
				&& instruction.operand is MethodInfo method && method.DeclaringType == typeof(byte[,]) && method.Name == "Set")
				.ToArray();
			if (stores.Length != 1)
			{
				throw new InvalidOperationException("Expected one native trader render fluid store.");
			}

			stores[0].operand = AccessTools.Method(typeof(TraderRenderFluidPatch), nameof(WriteFluidCell));
			return code;
		}

		// Native lifepods can sit on the bottom boundary; their trader seat is
		// another seven blocks down. Guard only the cell write, not the rest of
		// the native render callback (including local trader selection).
		private static void WriteFluidCell(byte[,] fluid, int x, int y, byte value)
		{
			if ((uint)x < (uint)fluid.GetLength(0) && (uint)y < (uint)fluid.GetLength(1)
				&& (PatchBridge.Impl is not { IsSessionActive: true } || FluidWorldSync.Ready))
			{
				fluid[x, y] = value;
			}
		}
	}

	// The camera clears its per-frame candidate at the end of LateUpdate. Keep the
	// open trader across missed render callbacks, but still close on lost reach.
	[HarmonyPatch(typeof(PlayerCamera), "LateUpdate")]
	internal static class KeepOpenTraderPatch
	{
		private static void Prefix(PlayerCamera __instance, out TraderScript? __state) => __state = TraderAccess.OpenTrader(__instance);

		private static void Postfix(PlayerCamera __instance, TraderScript? __state) => TraderAccess.Restore(__instance, __state);
	}

	[HarmonyPatch(typeof(TraderScript), nameof(TraderScript.OnUse))]
	internal static class UseTraderPatch
	{
		private static bool Prefix(TraderScript __instance)
		{
			if (PatchBridge.Impl is not { IsSessionActive: true })
			{
				return true;
			}

			var camera = PlayerCamera.main;
			if (!TraderAccess.CanReach(camera, __instance))
			{
				return false;
			}

			if (!camera.tradeMenu.activeSelf)
			{
				camera.currentTrader = __instance;
				camera.lastTrader = __instance;
			}
			return true;
		}
	}

	[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.ToggleTradeMenu))]
	internal static class ToggleTradePatch
	{
		private static bool Prefix(PlayerCamera __instance) =>
			PatchBridge.Impl is not { IsSessionActive: true } || __instance.tradeMenu.activeSelf
			|| TraderAccess.CanReach(__instance, __instance.currentTrader);
	}

	[HarmonyPatch(typeof(TraderScript), "Awake")]
	internal static class TraderOriginPatch
	{
		private static void Postfix(TraderScript __instance) => TraderLocator.OriginOf(__instance);
	}

	/// <summary>Guest in a live session: the trader's stock generation is skipped — the host's snapshot supplies the stock.</summary>
	[HarmonyPatch(typeof(TraderScript), "GenerateInventory")]
	internal static class TraderStartPatch
	{
		private static bool Prefix(TraderScript __instance)
		{
			if (PatchBridge.Impl is not { } bridge || !bridge.IsSessionActive || bridge.IsHostMode)
			{
				return true;
			}

			__instance.items = []; // empty until the host's authoritative snapshot arrives (world entry / 5 s fallback)
			return false;
		}
	}

	/// <summary>Guest in a live session: the death drop is skipped — the host drops alone and the item domain syncs the loot (a second local roll would double it).</summary>
	[HarmonyPatch(typeof(TraderScript), "DropInventory")]
	internal static class TraderDropInventoryPatch
	{
		private static bool Prefix(BuildingEntity ___build)
		{
			if (PatchBridge.Impl is not { IsSessionActive: true } bridge)
			{
				return true;
			}

			return PrepareDrop(___build, bridge.IsHostMode);
		}

		internal static bool PrepareDrop(BuildingEntity building, bool host)
		{
			// Only the native death transition calls DropInventory. A lethal hit
			// can skip the living trader's hostility branch that clears cantHit.
			if (building.health < 200f)
			{
				building.cantHit = false;
			}
			return host;
		}
	}

	/// <summary>Report the result of the native purchase. Each button closes over a
	/// stock entry, which can expire when an authoritative update replaces the list.</summary>
	[HarmonyPatch(typeof(TraderScript), "TryPurchase")]
	internal static class TryPurchasePatch
	{
		private static bool Prefix(TraderScript __instance, TraderItem item, out float? __state)
		{
			__state = null;
			if (PatchBridge.Impl is not { IsSessionActive: true } bridge)
			{
				return true;
			}

			if (!TraderAccess.CanReach(PlayerCamera.main, __instance) || __instance.items?.Contains(item) != true)
			{
				return false;
			}

			if (!bridge.IsHostMode)
			{
				var price = __instance.ItemPrice(item);
				// Both branches name the exact offer and get a single host receipt.
				var action = __instance.valueGiven < price ? TraderActionKind.PurchaseDeclined : TraderActionKind.Purchase;
				bridge.OnTraderActionReported(__instance, action, item.id, 0, price, item);
				return false;
			}

			__state = __instance.reputation;
			return true;
		}

		private static void Postfix(TraderScript __instance, TraderItem item, float? __state)
		{
			// An unaffordable purchase changes reputation. The build-health refusal is silent.
			if (__state is { } reputation && __instance.reputation < reputation && __instance.items.Contains(item))
			{
				PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.PurchaseDeclined, item.id, 0, 0);
			}
			else if (__state.HasValue && !__instance.items.Contains(item))
			{
				// A host's own purchase ran through the native sale and pickup.
				PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.Purchase, item.id, 0, 0);
			}
		}
	}

	/// <summary>
	/// GiveItem: report the locally-executed hand-in with the ids read BEFORE the call (the
	/// game destroys the item on success, so a Postfix cannot read it afterwards), and
	/// only when the write is verified — the trader's lifetime credit really moved. The
	/// reported VALUE is that verified credit, not the item's own value: the native method
	/// clamps the credit to what is left of <c>MAX_VALUE_GIVEN</c>
	/// (<c>TraderScript.cs:620-627</c>) while the item can be worth more, and a hand-in
	/// that credited nothing (the cap already reached) must report nothing at all —
	/// otherwise the host would credit more than this client did. The item's INSTANCE id
	/// rides along for the same reason it is read here: the host judges the claim against
	/// its own row for that instance, and the object is gone by the time a Postfix runs.
	/// A call the remote drag window took is not a local hand-in: the OWNER's trader
	/// performs it.
	/// </summary>
	[HarmonyPatch(typeof(TraderScript), "GiveItem")]
	internal static class GiveItemPatch
	{
		private static bool Prefix(TraderScript __instance, Item item, out GiveItemState __state)
		{
			__state = new GiveItemState(
				item != null ? item.id : string.Empty, // Unity object — ==
				item != null ? item.GetComponent<ItemInstanceId>()?.Id ?? 0 : 0, // Unity object — ==
				__instance != null ? __instance.totalValueGiven : 0, // Unity object — ==
				item != null && RemoteDragProxyQuery.IsProxy(item) && RemoteDragIntentWindow.Current.IsOpen);
			return PatchBridge.Impl is not { IsSessionActive: true } || TraderAccess.Available(__instance);
		} // Unity object — ==

		private static void Postfix(TraderScript __instance, GiveItemState __state)
		{
			if (__state.TakenByTheRemoteDragWindow || __instance == null) // Unity object — ==
			{
				return;
			}

			var credited = __instance.totalValueGiven - __state.CreditBefore;
			if (credited <= 0)
			{
				return;
			}

			PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.GiveItem, __state.ItemId, __state.ItemInstanceId, credited);
		}

		/// <summary>What the Postfix needs after a call that destroys its item.</summary>
		private readonly record struct GiveItemState(string ItemId, ulong ItemInstanceId, int CreditBefore, bool TakenByTheRemoteDragWindow);
	}

	// Native host clicks already make one decision. A guest asks for the
	// decision before spending a bite or receiving skill or mood changes.
	private static bool RunLocally(TraderScript trader, TraderActionKind action)
	{
		if (PatchBridge.Impl is not { IsSessionActive: true } bridge)
		{
			return true;
		}
		var camera = PlayerCamera.main;
		if (!TraderAccess.CanReach(camera, trader))
		{
			return false;
		}

		var body = camera.body;
		if ((action == TraderActionKind.Hug && (body.charType == 2 || (body.charType == 1 && body.happiness > -50f)))
			|| (action == TraderActionKind.Haggle && (trader.haggleAmount >= 10f || (body.charType == 2 && trader.character != 2)))
			|| (action == TraderActionKind.MoveTo && (!trader.farEnoughToMove || trader.didMove)))
		{
			camera.PlayUISound(PlayerCamera.UISoundType.Deny, 1f);
			return false;
		}
		if (bridge.IsHostMode)
		{
			return true;
		}
		bridge.OnTraderActionReported(trader, action, "", 0, 0);
		return false;
	}

	[HarmonyPatch(typeof(TraderScript), "TryHaggle")]
	internal static class TryHagglePatch
	{
		private static bool Prefix(TraderScript __instance) => RunLocally(__instance, TraderActionKind.Haggle);

		private static void Postfix(TraderScript __instance, bool __runOriginal)
		{
			if (__runOriginal)
			{
				PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.Haggle, "", 0, 0);
			}
		}
	}

	[HarmonyPatch(typeof(TraderScript), "Threaten")]
	internal static class ThreatenPatch
	{
		private static bool Prefix(TraderScript __instance)
		{
			if (PatchBridge.Impl is not { IsSessionActive: true } bridge)
			{
				return true;
			}
			if (!TraderAccess.CanReach(PlayerCamera.main, __instance) || __instance.reputation < 30f)
			{
				return false;
			}
			if (bridge.IsHostMode)
			{
				return true;
			}

			// The native roll can start combat. Only the host draws it. Keep the
			// personal consequences on the actor, even when the outcome is a warning.
			var body = PlayerCamera.main.body;
			body.happiness -= 5f;
			body.traumaAmount += 5f;
			bridge.OnTraderActionReported(__instance, TraderActionKind.Threaten, "", 0, 0);
			return false;
		}

		private static void Postfix(TraderScript __instance, bool __runOriginal)
		{
			if (__runOriginal)
			{
				PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.Threaten, "", 0, 0);
			}
		}
	}

	[HarmonyPatch(typeof(TraderScript), "TryHug")]
	internal static class TryHugPatch
	{
		private static bool Prefix(TraderScript __instance) => RunLocally(__instance, TraderActionKind.Hug);

		private static void Postfix(TraderScript __instance, bool __runOriginal)
		{
			if (__runOriginal)
			{
				PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.Hug, "", 0, 0);
			}
		}
	}

	[HarmonyPatch(typeof(TraderScript), "AskToMove")]
	internal static class AskToMovePatch
	{
		private static bool Prefix(TraderScript __instance) => RunLocally(__instance, TraderActionKind.MoveTo);

		private static void Postfix(TraderScript __instance, bool __runOriginal)
		{
			if (__runOriginal)
			{
				PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.MoveTo, "", 0, 0);
			}
		}
	}

	[HarmonyPatch(typeof(TraderScript), "MeetPlayer")]
	internal static class MeetPlayerPatch
	{
		private static void Postfix(TraderScript __instance) =>
			PatchBridge.Impl?.OnTraderActionReported(__instance, TraderActionKind.MeetPlayer, "", 0, 0);
	}

	/// <summary>TraderScript.Swing: the hostile swing ran locally (animation +
	/// sound + local damage already applied) — report the presentation so the
	/// peers replay it on their same-position trader.</summary>
	[HarmonyPatch(typeof(TraderScript), "Swing")]
	internal static class TraderSwingPatch
	{
		/// <summary>
		/// A guest's trader COPY must not swing on its own: the host's trader is authoritative, and a copy that decides for
		/// itself swings at a different moment and angle (measured 2026-11-02: with a hostile trader in range, BOTH clients
		/// logged `reported`, with different direction vectors — each was animating its own swing instead of one being
		/// replayed). The host keeps the native swing and reports it; everyone else receives it through
		/// <see cref="TraderSwingReplay"/>, which does not call this method, so there is no recursion.
		/// </summary>
		private static bool Prefix(TraderScript __instance) =>
			PatchBridge.Impl is not { } bridge || !bridge.IsSessionActive || bridge.IsHostMode;

		/// <summary>
		/// Harmony still runs a postfix when a prefix skipped the original, so the gate has to be repeated here: only the
		/// client that actually performed the swing reports it. Without the repeat a guest suppressed the native call and
		/// reported anyway — 494 reports in ten seconds from a copy swinging on its own timer.
		/// </summary>
		private static void Postfix(TraderScript __instance)
		{
			if (PatchBridge.Impl is not { } bridge || !bridge.IsSessionActive || !bridge.IsHostMode)
			{
				return;
			}

			bridge.OnTraderSwing(__instance);
		}
	}
}
