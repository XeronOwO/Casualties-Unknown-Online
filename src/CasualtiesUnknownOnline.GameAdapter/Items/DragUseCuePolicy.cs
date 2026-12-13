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

	internal static DragCueAction Center(ItemUseFamily family, float condition, bool medical)
	{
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
}
