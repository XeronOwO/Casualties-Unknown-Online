using System;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The game centres the local ring at map edges and docks either inventory during a trade.
/// Only a free-standing remote ring follows its owner through the close animation.
/// </summary>
[HarmonyPatch(typeof(PlayerCamera), "HandleTradeMenu")]
internal static class PlayerCameraHandleTradeMenuPatch
{
	private static bool Prefix(PlayerCamera __instance) =>
		UseNativeAnchor(__instance.tradeMenu.activeSelf, RemoteBackpackView.IsOpen, __instance.radialOpen, RemoteBackpackView.ClosingBody != null);

	private static void Postfix(PlayerCamera __instance)
	{
		if (!__instance.tradeMenu.activeSelf || __instance.tradeMenu.transform is not RectTransform menu
			|| menu.parent is not RectTransform viewport)
		{
			return;
		}

		var width = viewport.rect.width;
		var dock = TraderDock.Fit(width);
		var ring = __instance.radialMenu;
		// The native container travels with the ring and cancels its vertical offset.
		ring.anchoredPosition = new Vector2(dock.Ring - width / 2, ring.anchoredPosition.y);

		// The prefab mixes left and centre anchors. Keep its reference width so
		// the stock, buttons, reputation and drop target travel as a group.
		const float designWidth = 1920;
		var inventoryX = (dock.Ring - dock.Center) / dock.Scale - designWidth / 2;
		var back = (RectTransform)__instance.traderContainerClose.transform;
		var backX = inventoryX - 166 / dock.Scale;
		if (menu.sizeDelta.x == designWidth - width && menu.anchoredPosition.x == dock.Center - width / 2
			&& menu.localScale.x == dock.Scale && back.anchoredPosition.x == backX)
		{
			return;
		}

		menu.sizeDelta = new Vector2(designWidth - width, menu.sizeDelta.y);
		menu.anchoredPosition = new Vector2(dock.Center - width / 2, menu.anchoredPosition.y);
		menu.localScale = new Vector3(dock.Scale, dock.Scale, 1);
		// These two controls belong to the unscaled inventory, even though
		// the prefab places them under the merchant's root.
		back.localScale = new Vector3(1 / dock.Scale, 1 / dock.Scale, 1);
		back.anchoredPosition = new Vector2(backX, back.anchoredPosition.y);
		if (menu.Find("YourInv") is RectTransform heading)
		{
			heading.localScale = back.localScale;
			heading.anchoredPosition = new Vector2(inventoryX, dock.HeadingY(viewport.rect.height));
		}
	}

	internal static bool UseNativeAnchor(bool trading, bool focused, bool radialOpen, bool closing) =>
		trading || (!focused && (radialOpen || !closing));

	internal readonly record struct TraderDock(float Center, float Scale, float Ring)
	{
		internal float HeadingY(float height) => (height / 2 - 122) / Scale - height / 2;

		internal static TraderDock Fit(float width)
		{
			// Bounds in the native 1080-high canvas. Include both hand labels,
			// which extend beyond the ring, and keep the ring's drag geometry intact.
			const float margin = 16;
			const float leftLabel = 357;
			const float rightLabel = 391;
			const float stockLeft = 860;
			const float dropRight = 128;
			const float gap = 12;
			var ring = Math.Min(width / 2 + 571, width - rightLabel - margin);
			var available = ring - leftLabel - gap - margin;
			var scale = Math.Clamp(available / (stockLeft + dropRight), 0.65f, 1);
			var center = Math.Min(width / 2, ring - leftLabel - gap - dropRight * scale);
			return new TraderDock(Math.Max(margin + stockLeft * scale, center), scale, ring);
		}
	}
}
