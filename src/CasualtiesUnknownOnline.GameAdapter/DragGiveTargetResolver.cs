using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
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

	private static (InvButton? Button, bool Background) FirstHit(List<RaycastResult> uiCasts)
	{
		foreach (var hit in uiCasts)
		{
			if (hit.gameObject.TryGetComponent<InvButton>(out var button) && button.Overlaps(uiCasts))
			{
				return (button, false);
			}

			if (hit.gameObject.CompareTag("ContainerBack"))
			{
				return (null, true);
			}
		}

		return default;
	}

	// A destroyed container can leave its buttons in the native raycast list for one frame. A stale hit
	// must consume both kinds of release, including a proxy whose native fallback would drop it.
	internal static bool OverStalePanel(PlayerCamera camera, List<RaycastResult> uiCasts) =>
		camera.containerMenu != null && camera.containerMenu.activeSelf && StalePanelHit(camera, FirstHit(uiCasts));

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

			if (item.TryGetComponent<Container>(out var bag) && !HasBatteryAction(dragItem, item))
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

			var refusal = item != null && HasPriorityInteraction(camera.body, dragItem, item)
				? DragCueAction.Unavailable
				: SlotRefusal(dragItem, focused.slots[button.slot]);
			return new DragGiveTarget(RemoteBackpackView.FocusedSteamId, TargetSlotIndex: button.slot, OccupantId: occupantId, Refusal: refusal)
			{
				Slot = button.transform,
			};
		}

		// ContainerItem buttons name contents, not body slots. Wearable buttons belong to a separate strip.
		return button.transform.parent == camera.contPopulate.transform
			? ContainerHit(dragItem, camera.currentContainer)
			: new DragGiveTarget(0);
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
