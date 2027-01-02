using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>Owns the completed page until the next native screen covers it. Only the count is always visible.</summary>
internal sealed class StoryWaitView(ISessionControl session, StoryChannel story, ILocalizationService text)
{
	private const int PageSize = 8;
	private ScrollableText? _last;
	private GameObject? _cover;
	private TextMeshProUGUI? _caption;
	private TextMeshProUGUI? _tooltip;
	private IReadOnlyList<ulong>? _readers;
	private IReadOnlyList<ulong>? _pending;
	private string? _language;
	private string[] _missing = [];
	private int _page;

	internal bool Visible => _caption != null && _caption.gameObject.activeInHierarchy;
	internal string Caption => Visible ? _caption!.text : text.T("wait.story");

	internal void Observe(ScrollableText? note) => _last = note;

	internal bool Retain(ScrollableText note, string content)
	{
		if (note != _last || !session.InWorldRemoteSteamIds().Any())
		{
			return false;
		}

		_last = null;
		_cover = note.gameObject;
		note.enabled = false;
		note.text.text = content;
		var group = _cover.GetComponent<CanvasGroup>() ?? _cover.AddComponent<CanvasGroup>();
		group.interactable = false;
		return true;
	}

	internal void Refresh(WorldGeneration scene, bool waiting)
	{
		if (!session.SessionActive || scene.generatingWorld || scene.loadingObject != null && scene.loadingObject.activeInHierarchy)
		{
			Clear();
			return;
		}
		if (!waiting || PlayerCamera.main == null || PlayerCamera.main.mainCanvas == null)
		{
			if (_caption != null)
			{
				RemoveNotice();
			}
			return;
		}

		var canvas = PlayerCamera.main.mainCanvas;
		if (_caption == null || _tooltip == null)
		{
			OnlineUiControlFactory.ReadRowTemplate(canvas.transform, out var style, out _, out _, out _);
			_caption = Label("Story Progress", canvas.transform, style);
			_tooltip = Label("Story Readers", _caption.transform.parent, style);
			_tooltip.transform.parent.gameObject.SetActive(false);
			_readers = null;
		}

		var changed = _readers != story.Readers || _pending != story.Pending || _language != text.Language;
		if (changed)
		{
			_readers = story.Readers;
			_pending = story.Pending;
			_language = text.Language;
			_page = 0;
			// A guest may still see its own row pending until its final click reaches the host.
			var local = session.LocalSteamId;
			var host = session.Role == SessionRole.Host ? local : session.HostSteamId;
			var rows = _readers.Select(id => (id, id == local ? session.LocalDisplayName :
				session.TryGetMember(id, out var member) ? member.DisplayName : "", id != local && _pending.Contains(id)));
			_missing = PartyNames.MissingNames(rows, local, host, text);
			var total = _readers.Count;
			_caption.text = total == 0 ? text.T("wait.story") : $"{text.T("wait.story")} ({total - _missing.Length}/{total})";
		}

		var unit = Mathf.Clamp(Screen.height / 48f, 14f, 26f) / canvas.scaleFactor;
		var panel = Fit(_caption, unit, new Vector2(-unit, unit));
		var hovered = _missing.Length > 0 && RectTransformUtility.RectangleContainsScreenPoint(panel, Input.mousePosition,
			canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
		var list = _tooltip.transform.parent.gameObject;
		if (hovered != list.activeSelf)
		{
			list.SetActive(hovered);
			changed = true;
		}
		if (!hovered)
		{
			_page = 0;
			return;
		}

		var pages = (_missing.Length + PageSize - 1) / PageSize;
		var page = Mathf.Clamp(_page - Math.Sign(Input.mouseScrollDelta.y), 0, pages - 1);
		if (changed || _page != page)
		{
			_page = page;
			var names = string.Join("\n", _missing.Skip(page * PageSize).Take(PageSize));
			_tooltip.text = text.T("story.reading") + "\n" + names + (pages > 1 ? "\n" + text.Format("character.more", page + 1, pages) : "");
		}
		Fit(_tooltip, unit, Vector2.up * (panel.rect.height + unit * 0.3f));
	}

	private static TextMeshProUGUI Label(string name, Transform parent, OnlineUiControlTypography style)
	{
		var panel = OnlineUiSurfaceParts.CreateRect(name, parent, typeof(Image));
		var background = panel.GetComponent<Image>();
		background.raycastTarget = false;
		background.color = new Color(0.035f, 0.04f, 0.05f, 0.9f);
		panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.right;
		var label = OnlineUiWorldOverlayParts.CreateLabel(name + " Text", panel, style, TextAlignmentOptions.MidlineLeft);
		label.richText = false;
		label.color = Color.white;
		return label;
	}

	private static RectTransform Fit(TextMeshProUGUI text, float unit, Vector2 position)
	{
		var panel = (RectTransform)text.transform.parent;
		if (text.fontSize != unit || panel.anchoredPosition != position || text.havePropertiesChanged)
		{
			text.fontSize = unit;
			var pad = unit * 0.45f;
			panel.anchoredPosition = position;
			panel.sizeDelta = new Vector2(text.preferredWidth + 4 * pad, text.preferredHeight + 2 * pad);
			OnlineUiSurfaceParts.Stretch(text.rectTransform, 2 * pad, 2 * pad, pad, pad);
		}
		return panel;
	}

	private void RemoveNotice()
	{
		if (_caption != null)
		{
			Object.Destroy(_caption.transform.parent.gameObject);
		}
		_caption = _tooltip = null;
		_readers = _pending = null;
		_missing = [];
	}

	internal void Clear()
	{
		_last = null;
		if (_cover != null)
		{
			Object.Destroy(_cover);
			_cover = null;
		}
		RemoveNotice();
	}
}
