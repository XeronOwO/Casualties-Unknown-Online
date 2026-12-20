using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

internal static class RemoteItemSlot
{
	internal static void Align(Item item, Transform parent, Limb? wearLimb)
	{
		item.transform.localPosition = Vector3.zero;
		if (wearLimb != null)
		{
			item.transform.localEulerAngles = Vector3.zero;
			return;
		}

		// Body.PickUpItem compensates for the hand's scale, including mirrored limbs.
		var slot = parent.GetComponent<InventorySlot>();
		var angle = item.Stats.slotRotation;
		if (slot != null && slot.limb != null)
		{
			var scale = slot.limb.transform.localScale.x;
			item.transform.localScale = new Vector3(scale == 0f ? 1f : 1f / scale, 1f, 1f);
			if (slot.slot > 2 && item.Stats.HasTag("backflip"))
			{
				angle -= 90f;
			}
		}
		item.transform.localEulerAngles = new Vector3(0f, 0f, angle);
	}
}
