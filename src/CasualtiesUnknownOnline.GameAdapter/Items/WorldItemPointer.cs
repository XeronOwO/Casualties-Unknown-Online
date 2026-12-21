using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>Use the same label and Item layer as PlayerCamera.HandleStartDragging.</summary>
internal sealed class WorldItemPointer(ISessionControl session, IItemControl items, ISpectatorControl spectator) : IWorldItemPointer
{
	public bool IsWorldItemUnderPointer(float guiX, float guiY) =>
		session.SessionActive && Camera.main != null
		&& Hit(new Vector2(guiX, Screen.height - guiY), out _, out _);

	public bool ClaimMiddlePress(float screenX, float screenY)
	{
		var player = PlayerCamera.main;
		if (!session.SessionActive || !session.LocalInWorld || Camera.main == null || player == null ||
			player.body == null || EventSystem.current == null || NativeWorldUi.CoversWorld(player) ||
			player.dragItem != null || player.blockItemUsage ||
			KeyBinds.GetBind("iteminteract") == KeyCode.Mouse2 || KeyBinds.GetBind("attack") == KeyCode.Mouse2)
		{
			return true;
		}

		var hit = Hit(new Vector2(screenX, screenY), out var item, out var overUi);
		if (!hit)
		{
			return overUi;
		}

		// An item consumes the press even if it just moved, is blocked or cannot fit.
		var body = player.body;
		if (!overUi && item != null && !spectator.IsSpectator && body.conscious && body.allowUseItem
			&& ItemWorldSync.IsStandaloneWorldItem(item) && !ItemWorldSync.HasPendingConditionDestroy(item)
			&& items.IsWorldItemRegistered(ItemInstanceId.Read(item)) && !item.Stats.HasTag("noautopickup")
			&& body.DoPickupCheck(item))
		{
			// Native auto-wear drops the previous wearable. A shortcut must not discard it.
			if (item.Stats.wearable && body.GetWearableBySlotID(item.Stats.wearSlotId) != null)
			{
				if (body.FirstEmptySlot() is { } slot)
				{
					body.PickUpItem(item, slot);
				}
			}
			else
			{
				body.AutoPickUpItem(item);
			}
		}
		return true;
	}

	private static bool Hit(Vector2 screen, out Item? item, out bool overUi)
	{
		overUi = false;
		if (EventSystem.current != null)
		{
			var hits = UIUtil.GetEventSystemRaycastResults(screen);
			foreach (var hit in hits)
			{
				if (hit.gameObject.TryGetComponent<ItemLabel>(out var label))
				{
					item = label.refItem;
					return true;
				}
				if (hit.gameObject.layer == LayerMask.NameToLayer("UI"))
				{
					overUi = true;
				}
			}
		}

		var collider = Physics2D.OverlapPoint(Camera.main.ScreenToWorldPoint(screen), LayerMask.GetMask("Item"));
		item = collider != null ? collider.GetComponent<Item>() : null;
		return collider != null;
	}
}
