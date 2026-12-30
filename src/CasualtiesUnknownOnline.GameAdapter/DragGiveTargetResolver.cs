using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>
/// One resolution of "what does this release point at in another player's displayed inventory": the give
/// target, shared by the release seam (which turns it into the intent) and the drag cue (which must hide its
/// USE label when the release would be a GIVE). One resolution, because a label and a release that resolve
/// the pointer separately can name different players — the defect this type exists to make impossible.
///
/// <para>
/// The reads are the native release body's own — the first overlapping inventory button's item (the gate and
/// the value <c>TryPerformInventoryAction</c> itself reads), and the container window's back panel, whose
/// branch loads into <c>currentContainer</c> — plus a third for the one target that carries no item: a body
/// slot of the displayed clone, whose index the native R8/R9 branch would otherwise run against the LOCAL
/// body. The ring is what makes those targets the clone's: <see cref="InvButtonBodyPatch"/> answers
/// every button's <c>get_body</c> from the focused clone exactly while the view is open.
/// </para>
///
/// <para>
/// The world fallback needs no read here: <c>CloneInventoryRenderer</c> disables every proxy collider
/// ("never pickable/blocking"), so the release's own <c>Physics2D.OverlapPoint</c> cannot reach one.
/// </para>
/// </summary>
internal static class DragGiveTargetResolver
{
	internal static bool OverSlot(List<RaycastResult> uiCasts) => FirstHit(uiCasts).Button != null;

	private static (InvButton? Button, bool Background) FirstHit(List<RaycastResult> uiCasts, PlayerCamera? camera = null)
	{
		foreach (var hit in uiCasts)
		{
			if (hit.gameObject.TryGetComponent<InvButton>(out var button) && button.Overlaps(uiCasts))
			{
				return (button, false);
			}

			// TryPerformUIActions gives an earlier trader, centre or tool hit priority over slots behind it.
			if (camera != null && camera.tradeMenu.activeSelf && ((hit.gameObject.CompareTag("TradeThing") && camera.currentTrader != null)
				|| (hit.gameObject.CompareTag("RadialCenter") && DragUseCenter.IsUnderPointer(camera))
				|| hit.gameObject.GetComponent<WoundViewLimb>() != null
				|| hit.gameObject == camera.customizeOpenObject || hit.gameObject == camera.craftButton))
			{
				return default;
			}

			if (hit.gameObject.CompareTag("ContainerBack"))
			{
				return (null, true);
			}
		}

		return default;
	}

	// A local panel can take the gesture while InvButton still displays the teammate's slots.
	// Letting native inventory code mutate that proxy would consume only the local half of a pair.
	internal static bool BlockedRemoteSlot(PlayerCamera camera, List<RaycastResult> uiCasts)
	{
		if (!RemoteBackpackView.IsOpen || GiveGestureModePolicy.Read(camera) != GiveGestureMode.OwnUi)
		{
			return false;
		}

		var (button, background) = FirstHit(uiCasts, camera);
		return IsProxySlot(button != null && button.isBody, button != null && RemoteDragProxyQuery.IsProxy(button.refItem),
			background || (button != null && button.transform.parent == camera.contPopulate.transform), RemoteBackpackView.HasRemotePanel(camera));
	}

	internal static bool IsProxySlot(bool bodySlot, bool proxyItem, bool panelHit, bool remotePanel) =>
		bodySlot || proxyItem || (panelHit && remotePanel);

	// A destroyed container can leave its buttons in the native raycast list for one frame. A stale hit
	// must consume both kinds of release, including a proxy whose native fallback would drop it.
	internal static bool OverStalePanel(PlayerCamera camera, List<RaycastResult> uiCasts) =>
		camera.containerMenu != null && camera.containerMenu.activeSelf && StalePanelHit(camera, FirstHit(uiCasts, camera));

	private static bool StalePanelHit(PlayerCamera camera, (InvButton? Button, bool Background) hit)
	{
		var button = hit.Button;
		if (button == null)
		{
			return hit.Background && !RemoteBackpackView.IsPanelTarget(camera.currentContainer);
		}

		if (button.isBody || button.transform.parent != camera.contPopulate.transform)
		{
			return false;
		}

		var item = button.refItem;
		return !RemoteBackpackView.IsPanelTarget(camera.currentContainer) || item == null
			|| !item.TryGetParentContainer(out var parent) || parent != camera.currentContainer;
	}

	/// <summary>Null means no inventory hit. An unbound hit must consume the release.</summary>
	internal static DragGiveTarget? Resolve(Item? dragItem, PlayerCamera? camera, List<RaycastResult>? uiCasts)
	{
		if (dragItem == null || camera == null || uiCasts is null || uiCasts.Count == 0)
		{
			return null;
		}

		var hit = FirstHit(uiCasts);
		if (StalePanelHit(camera, hit))
		{
			return new DragGiveTarget(0);
		}

		var button = hit.Button;
		if (button == null)
		{
			return hit.Background ? ContainerHit(dragItem, camera.currentContainer) : null;
		}

		return ResolveButton(dragItem, camera, button);
	}

	internal static DragGiveTarget ResolveButton(Item dragItem, PlayerCamera camera, InvButton button)
	{
		var focused = RemoteBackpackView.FocusedBody;
		if (focused == null || camera.body == null
			|| (button.isBody && (button.slot >= focused.slots.Length || focused.slots[button.slot] == null)))
		{
			return new DragGiveTarget(0);
		}

		var item = button.GetItem();
		var occupantId = RemoteDragProxyQuery.InstanceId(item);
		if (item != null)
		{
			if (occupantId == 0 || !RemoteDragProxyQuery.IsProxy(item) || RemoteDragProxyQuery.OwnerSteamId(item) != RemoteBackpackView.FocusedSteamId)
			{
				return new DragGiveTarget(0);
			}

			if (Interaction(camera.body, dragItem, item) is { } action)
			{
				return Pair(RemoteBackpackView.FocusedSteamId, occupantId, item, action, false,
					dragItem.GetComponentInParent<Body>() == camera.body);
			}

			if (item.TryGetComponent<Container>(out var bag))
			{
				return ContainerHit(dragItem, bag) with { Slot = button.transform };
			}
		}

		if (button.isBody)
		{
			if (focused.HoldingItem(button.slot) != (item != null))
			{
				return new DragGiveTarget(0);
			}

			return new DragGiveTarget(RemoteBackpackView.FocusedSteamId, TargetSlotIndex: button.slot, OccupantId: occupantId,
				Refusal: SlotRefusal(dragItem, focused.slots[button.slot]))
			{
				Slot = button.transform,
			};
		}

		// ContainerItem buttons name contents, not body slots. Wearable buttons belong to a separate strip.
		return button.transform.parent == camera.contPopulate.transform
			? ContainerHit(dragItem, camera.currentContainer)
			: new DragGiveTarget(0);
	}

	// The focused ring can be closed mid-drag. A tool released on a real local device must never
	// reach the native unload call, which has no argument identifying the dragged proxy.
	internal static DragGiveTarget? ResolveTake(Item source, PlayerCamera camera, List<RaycastResult> uiCasts)
	{
		var button = FirstHit(uiCasts, camera).Button;
		if (button == null || camera.body == null || (button.isBody && (RemoteBackpackView.IsOpen || button.slot >= camera.body.slots.Length)))
		{
			return null;
		}

		var target = button.GetItem();
		if (target == null || RemoteDragProxyQuery.IsProxy(target) || Interaction(camera.body, source, target) is not { } action)
		{
			return null;
		}

		var carried = !RemoteBackpackView.IsOpen && camera.radialOpen && target.GetComponentInParent<Body>() == camera.body
			&& (button.isBody || button.transform.parent != camera.contPopulate.transform
				|| (target.TryGetParentContainer(out var parent) && parent == camera.currentContainer));
		return Pair(RemoteDragProxyQuery.OwnerSteamId(source), OperationTrace.IdOf(target), target, action, true, carried);
	}

	private static DragGiveTarget Pair(ulong remote, ulong receiverId, Item target, DragCueAction action, bool reverse, bool carried) =>
		new(remote, OccupantId: receiverId)
		{
			Interaction = carried ? action : DragCueAction.Unavailable,
			Receiver = target,
			Reverse = reverse,
		};

	// PlayerCamera.TryPerformInventoryAction R2-R6. A blocked pair is still a consumed hit.
	private static DragCueAction? Interaction(Body body, Item source, Item target)
	{
		if (HasBatteryAction(source, target))
		{
			var battery = target.battery;
			return BatteryAction(source.Stats.HasTag("tool"), battery.hasBattery,
				source.Stats is BatteryInfo info && info.GetType() == typeof(BatteryInfo) && info.maxCharge <= battery.maxAllowedCharge);
		}

		if (target.TryGetComponent<Container>(out var container))
		{
			if (!Input.GetKey(KeyBinds.GetBind("expanddesc")))
			{
				return null;
			}

			return source.container != null && !target.TryGetParentContainer(out _) && HasMovableChild(source, container)
				? DragCueAction.MoveContainerChildren : DragCueAction.CannotStore;
		}

		if (!body.CanCombine(target, source))
		{
			return null;
		}

		if (CraftingSync.IsLiquidPair(target, source))
		{
			return PourAction(CraftingSync.CanPour(target, source) && LiquidTransfer.instance == null,
				source.GetComponent<WaterContainerItem>().CurrentTotal, Input.GetKey(KeyBinds.GetBind("expanddesc")));
		}

		return source.id == target.id && target.condition < 1f && GameConsumeSemantics.CanMergeCondition(source)
			&& GameConsumeSemantics.CanMergeCondition(target) ? DragCueAction.CombineItems : DragCueAction.Unavailable;
	}

	internal static DragCueAction BatteryAction(bool tool, bool installed, bool fits) => tool
		? installed ? DragCueAction.UnloadBattery : DragCueAction.Unavailable
		: !installed && fits ? DragCueAction.LoadBattery : DragCueAction.Unavailable;

	internal static DragCueAction PourAction(bool canPour, float available, bool expanded) =>
		!canPour || !float.IsFinite(available) || available <= 0f ? DragCueAction.Unavailable
			: expanded ? DragCueAction.QuickTransferLiquid : DragCueAction.TransferLiquid;

	private static bool HasMovableChild(Item source, Container receiver)
	{
		for (var i = 0; i < source.transform.childCount; i++)
		{
			if (source.transform.GetChild(i).TryGetComponent<Item>(out var child)
				&& (child.container == null || child.container.GetHoldingWeight() <= 0f) && receiver.CanHoldItem(child))
			{
				return true;
			}
		}

		return false;
	}

	// TryPerformInventoryAction consumes these pairs before it can reach the slot swap/drop branch.
	internal static bool HasPriorityInteraction(Body body, Item source, Item target) =>
		HasBatteryAction(source, target) || target.TryGetComponent<Container>(out _) || body.CanCombine(target, source);

	private static bool HasBatteryAction(Item source, Item target) =>
		target.battery != null && (source.Stats.HasTag("tool") || source.Stats.HasTag("battery"));

	internal static DragCueAction? SlotRefusal(Item item, InventorySlot slot) =>
		SlotRefusal(item.Stats.wearable, item.Stats.wearableCanBeHeld, item.Stats.onlyHoldInHands, slot.isHand);

	internal static DragCueAction? SlotRefusal(bool wearable, bool wearableCanBeHeld, bool handOnly, bool handSlot) =>
		wearable && !wearableCanBeHeld ? DragCueAction.CannotHold : handOnly && !handSlot ? DragCueAction.HandOnly : null;

	private static DragGiveTarget ContainerHit(Item dragItem, Container? container)
	{
		if (container == null || !RemoteDragProxyQuery.IsProxy(container))
		{
			return new DragGiveTarget(0);
		}

		var item = container.GetComponent<Item>();
		// Container.LoadItem rejects a loaded source or nested destination before testing tag and weight limits.
		var fits = item != null && !item.TryGetParentContainer(out _)
			&& (dragItem.container == null || dragItem.container.GetHoldingWeight() <= 0f)
			&& container.CanHoldItem(dragItem);
		return new DragGiveTarget(RemoteDragProxyQuery.OwnerSteamId(item), RemoteDragProxyQuery.InstanceId(item),
			Refusal: fits ? null : DragCueAction.CannotStore);
	}
}
