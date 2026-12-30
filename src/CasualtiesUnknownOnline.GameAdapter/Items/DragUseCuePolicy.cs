using CasualtiesUnknownOnline.GameAdapter.Patches;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

internal static class DragUseCuePolicy
{
	internal static bool CanPreview(bool inSession, bool localDrag, bool interactHeld, GiveGestureMode mode) =>
		inSession && localDrag && interactHeld && mode == GiveGestureMode.DisplayedBackpack;

	// A proxy comes from one backpack. The other backpack may receive a dose, but
	// the two-party inventory protocol cannot move slots between two bystanders.
	internal static bool DifferentBackpack(ulong holder, ulong displayed) =>
		holder != 0 && displayed != 0 && holder != displayed;

	internal static ulong SupplyId(Item item) =>
		RemoteDragProxyQuery.IsProxy(item) ? RemoteDragProxyQuery.InstanceId(item) : OperationTrace.IdOf(item);

	internal static DragUseCue Decide(ulong target, bool readOnly, bool bound, DragCueAction action)
	{
		if (target == 0 || action == DragCueAction.Hidden)
		{
			return DragUseCue.Hidden;
		}

		return new DragUseCue(readOnly ? DragCueAction.ReadOnly : !bound ? DragCueAction.Unbound : action, target);
	}

	internal static DragUseCue ForGive(GameAdapterDomains domains, ulong source, DragGiveTarget hit, bool preview = false) =>
		CheckSight(domains, Give(hit.Reverse ? hit.OwnerSteamId : RemoteBackpackView.FocusedSteamId,
			RemoteBackpackView.IsReadOnly || (hit.Reverse && RemoteBackpackView.ReadOnlyDrag), source, hit, preview));

	internal static DragUseCue Give(ulong displayed, bool readOnly, ulong source, DragGiveTarget hit, bool preview = false)
	{
		if (hit.Interaction is { } interaction)
		{
			// Hover never registers items. Only the local half can acquire an identity at release.
			var pair = displayed == hit.OwnerSteamId && hit.ContainerId == 0 && hit.TargetSlotIndex == -1
				&& source != hit.OccupantId && (source != 0 || (preview && !hit.Reverse))
				&& (hit.OccupantId != 0 || (preview && hit.Reverse));
			return Decide(displayed, readOnly, pair, interaction);
		}

		var bound = source != 0 && displayed == hit.OwnerSteamId && source != hit.OccupantId
			&& !hit.Reverse && (hit.ContainerId != 0 ? hit.TargetSlotIndex == -1 && hit.ContainerId != source && hit.OccupantId == 0 : hit.TargetSlotIndex >= 0);
		var action = hit.Refusal ?? hit switch
		{
			{ ContainerId: not 0 } => DragCueAction.Store,
			{ OccupantId: 0 } => DragCueAction.Give,
			_ => DragCueAction.Replace,
		};
		return Decide(displayed, readOnly, bound, action);
	}

	internal static DragUseCue ForCenter(GameAdapterDomains domains, PlayerCamera camera, Item item)
	{
		var family = LocalUseItemEligibility.FamilyOf(item, ItemUseEntry.Inventory, domains.LimbUseSemantics,
			domains.ConsumeSemantics, domains.WearSemantics, domains.SolidFoodSemantics);
		var medical = family == ItemUseFamily.None && LocalUseItemEligibility.IsMedicalLimbUseItem(
			item, domains.LimbUseSemantics, domains.SolidFoodSemantics);
		return CheckSight(domains, Decide(RemoteBackpackView.FocusedSteamId, RemoteBackpackView.IsReadOnly, SupplyId(item) != 0,
			Center(family, item.condition, medical, camera.blockItemUsage)));
	}

	private static DragUseCue CheckSight(GameAdapterDomains domains, DragUseCue cue) =>
		(cue.CanGive || cue.CanUse) && !domains.InteractionVisibility.HasLineOfSight(domains.Session.LocalSteamId, cue.TargetSteamId)
			? cue with { Action = DragCueAction.OutOfSight }
			: cue;

	internal static DragCueAction Center(ItemUseFamily family, float condition, bool medical, bool blocked = false)
	{
		if (blocked)
		{
			return DragCueAction.Unavailable;
		}

		if (!LocalUseItemEligibility.CanUseInInventory(condition, family))
		{
			return medical && condition > 0f ? DragCueAction.Medical : DragCueAction.Unavailable;
		}

		return family switch
		{
			ItemUseFamily.Wear => DragCueAction.Wear,
			ItemUseFamily.Drink => DragCueAction.Drink,
			ItemUseFamily.SolidFood => DragCueAction.Feed,
			ItemUseFamily.BloodDraw => DragCueAction.DrawBlood,
			ItemUseFamily.Injection or ItemUseFamily.Topical or ItemUseFamily.LimbTool => DragCueAction.Medical,
			_ => DragCueAction.Unavailable,
		};
	}

	// The release runs this same native check with alerts enabled, including its line-of-sight marker.
	internal static DragUseCue Preview(DragUseCue cue, Body body, Item source) =>
		(cue.CanGive || cue.CanUse) && (body == null || !body.DoPickupCheck(source, true))
			? cue with { Action = DragCueAction.Unreachable }
			: cue;

	internal static void Refuse(GameAdapterDomains domains, DragCueAction action)
	{
		var text = action switch
		{
			DragCueAction.ReadOnly => domains.Localization.T("remote_backpack.gesture_refused"),
			DragCueAction.Unbound => domains.Localization.T("remote_backpack.not_synced"),
			DragCueAction.OutOfSight => domains.Localization.T("remote_backpack.out_of_sight"),
			DragCueAction.Medical => domains.Localization.T("remote_backpack.medical"),
			DragCueAction.HandOnly => domains.Localization.T("remote_backpack.hand_only"),
			DragCueAction.CannotHold => domains.Localization.T("remote_backpack.cannot_hold"),
			DragCueAction.CannotStore => domains.Localization.T("remote_backpack.cannot_store"),
			_ => domains.Localization.T("remote_backpack.cannot_use"),
		};
		domains.BackpackNotice.Show(text);
	}
}
