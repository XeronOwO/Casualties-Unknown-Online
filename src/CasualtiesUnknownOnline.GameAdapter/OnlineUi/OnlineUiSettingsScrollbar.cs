using UnityEngine;
using UnityEngine.UI;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>Use the same vertical bar as the game's settings menu. ScrollRect owns the thumb and input.</summary>
internal static class OnlineUiSettingsScrollbar
{
	// Reserve the width even when a page fits so wrapping cannot change its own scroll range.
	internal const float Width = 20f;
	internal const float GutterWidth = Width + 2f;

	internal static bool Bind(ScrollRect scroll, bool expandViewport)
	{
		var bar = scroll.verticalScrollbar ?? scroll.GetComponentInChildren<Scrollbar>(includeInactive: true);
		if (bar == null)
		{
			// Never instantiate the menu: its Start would take ownership of the game's settings.
			var source = Resources.Load<GameObject>("Special/SettingsMenu")?.GetComponentInChildren<Scrollbar>(includeInactive: true);
			if (source == null || source.handleRect == null)
			{
				return false;
			}

			bar = Object.Instantiate(source, scroll.transform, worldPositionStays: false);
		}

		var rect = (RectTransform)bar.transform;
		// The prefab adds a fixed 20 units to the handle and removes them from its travel.
		// Keep its horizontal artwork, but let ScrollRect's visible fraction set the entire height.
		if (bar.handleRect.parent is RectTransform track && track.parent == rect)
		{
			track.sizeDelta = new Vector2(track.sizeDelta.x, 0f);
			bar.handleRect.sizeDelta = new Vector2(bar.handleRect.sizeDelta.x, 0f);
		}

		rect.anchorMin = new Vector2(1f, 0f);
		rect.anchorMax = Vector2.one;
		rect.pivot = new Vector2(1f, 0.5f);
		rect.sizeDelta = new Vector2(Width, 0f);
		rect.anchoredPosition = Vector2.zero;
		bar.navigation = new Navigation { mode = Navigation.Mode.None };
		scroll.verticalScrollbar = bar;
		scroll.verticalScrollbarVisibility = expandViewport
			? ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport
			: ScrollRect.ScrollbarVisibility.AutoHide;
		scroll.verticalScrollbarSpacing = GutterWidth - Width;
		return true;
	}
}
