using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

internal static class DragUseCuePolicy
{
	internal static bool CanPreview(bool inSession, bool localDrag, bool interactHeld, GiveGestureMode mode) =>
		inSession && localDrag && interactHeld && mode == GiveGestureMode.DisplayedBackpack;

	internal static DragUseCue Decide(ulong target, bool readOnly, bool bound, DragCueAction action)
	{
		if (target == 0 || action == DragCueAction.Hidden)
		{
			return DragUseCue.Hidden;
		}

		return new DragUseCue(readOnly ? DragCueAction.ReadOnly : !bound ? DragCueAction.Unbound : action, target);
	}

	internal static DragUseCue ForGive(GameAdapterDomains domains, ulong source, DragGiveTarget hit) =>
		CheckSight(domains, Give(RemoteBackpackView.FocusedSteamId, RemoteBackpackView.IsReadOnly, source, hit,
			hit.TargetSlotIndex >= 0 && (hit.Occupied || !hit.Fits) && domains.Items.IsWorldItemRegistered(source)));

	internal static DragUseCue Give(ulong displayed, bool readOnly, ulong source, DragGiveTarget hit, bool world)
	{
		var container = hit.ContainerId != 0;
		var bound = source != 0 && displayed == hit.OwnerSteamId
			&& (container ? hit.TargetSlotIndex == -1 && hit.ContainerId != source : hit.TargetSlotIndex >= 0);
		// Carried hand-overs ask FirstAcceptingSlot. A ground pickup can only use the requested slot.
		var action = hit switch
		{
			{ ContainerId: not 0 } => hit.Fits ? DragCueAction.Store : DragCueAction.CannotStore,
			{ Occupied: false, Fits: true } => DragCueAction.Give,
			_ when !world => DragCueAction.FindFreeSlot,
			{ Occupied: true } => DragCueAction.Occupied,
			_ => DragCueAction.HandOnly,
		};
		return Decide(displayed, readOnly, bound, action);
	}

	internal static DragUseCue ForCenter(GameAdapterDomains domains, PlayerCamera camera, Item item)
	{
		var family = LocalUseItemEligibility.FamilyOf(item, ItemUseEntry.Inventory, domains.LimbUseSemantics,
			domains.ConsumeSemantics, domains.WearSemantics, domains.SolidFoodSemantics);
		var medical = family == ItemUseFamily.None && LocalUseItemEligibility.IsMedicalLimbUseItem(
			item, domains.LimbUseSemantics, domains.SolidFoodSemantics);
		return CheckSight(domains, Decide(RemoteBackpackView.FocusedSteamId, RemoteBackpackView.IsReadOnly, OperationTrace.IdOf(item) != 0,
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
			DragCueAction.Occupied => domains.Localization.T("remote_backpack.occupied"),
			DragCueAction.CannotStore => domains.Localization.T("remote_backpack.cannot_store"),
			_ => domains.Localization.T("remote_backpack.cannot_use"),
		};
		domains.BackpackNotice.Show(text);
	}
}
