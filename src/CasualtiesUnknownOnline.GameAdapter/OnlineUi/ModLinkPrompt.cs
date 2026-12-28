using System;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using static CasualtiesUnknownOnline.GameAdapter.OnlineUi.ModMenuWidgets;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

internal sealed class ModLinkPrompt(RectTransform panel, IModSettingsPage page, ModMenuWidgets ui,
	Action<string> open, Action<string> copy)
{
	private RectTransform? _cover;
	private CanvasGroup? _underlay;
	private bool _wasInteractable;

	internal void Request(ModWebsite website)
	{
		if (_cover != null)
		{
			return;
		}
		if (page.IsTrusted(website))
		{
			open(website.Address);
			return;
		}

		// A menu may open the next prompt in the same frame. A destroyed group
		// still occupies its slot until the frame ends, so reuse the panel's group.
		_underlay = panel.TryGetComponent<CanvasGroup>(out var existing) ? existing : panel.gameObject.AddComponent<CanvasGroup>();
		_wasInteractable = _underlay.interactable;
		_underlay.interactable = false;
		_cover = Fill(panel, "External website", new Color(0, 0, 0, 0.91f), blocks: true);
		_cover.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
		var border = Fill(_cover, "Frame", Color.white);
		OnlineUiSurfaceParts.Stretch(border, 70, 70, 175, 175);
		var box = Fill(border, "Prompt", Color.black);
		OnlineUiSurfaceParts.Stretch(box, 3, 3, 3, 3);
		box.gameObject.AddComponent<OnlineUiSurfaceMarker>();
		var title = ui.Label(box, "Question", page.T("mods.leave"), 26, TextAlignmentOptions.Center);
		OnlineUiSurfaceParts.Stretch(title.rectTransform, 25, 25, 16, 371);
		var warning = ui.Label(box, "Warning", page.T("mods.warning"), 21);
		OnlineUiSurfaceParts.Stretch(warning.rectTransform, 36, 36, 76, 276);
		var address = OnlineUiSurfaceParts.CreateRect("Destination", box);
		OnlineUiSurfaceParts.Stretch(address, 36, 36, 175, 160);
		var scroll = ModMenuContent.MakeScroll(address, "Address scroll", 0);
		scroll.scrollSensitivity = 40;
		var url = ui.Label(scroll.viewport, "URL", website.Address, 22, TextAlignmentOptions.TopLeft);
		url.color = new Color(0.66f, 0.92f, 1f);
		url.rectTransform.anchorMin = url.rectTransform.pivot = new Vector2(0, 1);
		url.rectTransform.anchorMax = Vector2.one;
		url.rectTransform.anchoredPosition = Vector2.zero;
		url.rectTransform.sizeDelta = new Vector2(0, Mathf.Ceil(url.GetPreferredValues(website.Address, 845, Mathf.Infinity).y) + 26);
		scroll.content = url.rectTransform;
		var note = ui.Label(box, "Trust scope", page.T("mods.remember") + "  " + website.Site, 18);
		note.enableAutoSizing = true;
		note.fontSizeMin = 14;
		note.fontSizeMax = 18;
		OnlineUiSurfaceParts.Stretch(note.rectTransform, 36, 36, 285, 97);

		Choice("yes", page.T("mods.yes"), 36, 125);
		var cancel = Choice("no", page.T("mods.no"), 176, 125);
		Choice("copy", page.T("mods.copy"), 316, 252);
		Choice("trust", page.T("mods.trust"), 583, 326);
		EventSystem.current?.SetSelectedGameObject(cancel);

		GameObject Choice(string key, string caption, float x, float width)
		{
			var button = ui.Action(box, key, caption, () =>
			{
				Close();
				if (key == "copy")
				{
					copy(website.Address);
				}
				if (key == "trust")
				{
					page.Trust(website);
				}
				if (key is "yes" or "trust")
				{
					open(website.Address);
				}
			}, width, 54);
			Place((RectTransform)button.transform, x, 358, width, 54);
			return button.gameObject;
		}
	}

	internal void Close()
	{
		if (_cover != null)
		{
			if (_underlay != null)
			{
				_underlay.interactable = _wasInteractable;
				_underlay = null;
			}
			_cover.gameObject.SetActive(false);
			Object.Destroy(_cover.gameObject);
			_cover = null;
		}
	}
}
