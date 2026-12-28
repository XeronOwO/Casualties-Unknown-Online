using System;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static CasualtiesUnknownOnline.GameAdapter.OnlineUi.ModMenuWidgets;
using Browser = UnityEngine.Application;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

internal sealed class ModMenuContent : IDisposable
{
	private readonly IModSettingsPage _page;
	private readonly ModMenuWidgets _ui;
	private readonly RectTransform _root;
	private readonly GameObject _nativeScroll;
	private readonly GameObject? _reset;
	private readonly ScrollRect _scroll;
	private readonly RectTransform _list;
	private readonly RectTransform _editor;
	private readonly OnlineUiRowReconciler _rows;
	private readonly OnlineUiDropdownPopup _popup;
	private readonly GameObject _searchBar;
	private readonly TMP_InputField _search;
	private readonly TextMeshProUGUI _searchLabel;
	private readonly Button _clear;
	private readonly Button _back;
	private readonly TextMeshProUGUI _title;
	private readonly ModLinkPrompt _links;
	private readonly float _width;
	private ModListing? _selected;
	private float _offset;
	private string? _language;
	private bool _wasResetVisible;

	internal ModMenuContent(RectTransform panel, ScrollRect native, IModSettingsPage page, ILogger log)
	{
		_page = page;
		_nativeScroll = native.gameObject;
		_reset = panel.Find("Reset")?.gameObject;
		_root = OnlineUiSurfaceParts.CreateRect("CUO Mods", panel, typeof(OnlineUiSurfaceMarker));
		_root.gameObject.SetActive(false);
		var rect = (RectTransform)native.transform;
		_root.anchorMin = rect.anchorMin;
		_root.anchorMax = rect.anchorMax;
		_root.pivot = rect.pivot;
		_root.sizeDelta = rect.sizeDelta;
		_root.anchoredPosition = rect.anchoredPosition;
		_width = rect.rect.width - OnlineUiSettingsScrollbar.GutterWidth;
		OnlineUiControlFactory.ReadRowTemplate(panel, out var typography, out var sprite, out var type, out var scale);
		_ui = new ModMenuWidgets(typography, log);
		_links = new ModLinkPrompt(panel, page, _ui, Browser.OpenURL, value => GUIUtility.systemCopyBuffer = value);
		_scroll = MakeScroll(_root, "Mods scroll", 68);
		_scroll.scrollSensitivity = native.scrollSensitivity;
		_list = CreatePage("Catalog");
		_editor = CreatePage("Local settings");
		var layout = _editor.gameObject.AddComponent<VerticalLayoutGroup>();
		layout.spacing = OnlineUiWindowView.LineSpacing;
		layout.childAlignment = TextAnchor.UpperLeft;
		layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
		layout.childForceExpandHeight = false;
		_editor.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		var views = new OnlineUiViewSource(log, "Mod settings", typography, page.Apply);
		_rows = new OnlineUiRowReconciler(_editor, views, OnlineUiWindowView.LineSpacing,
			OnlineUiWindowView.GapHeight, sprite, type, scale);
		_popup = OnlineUiDropdownPopup.Create(_root, OnlineUiSurfaceHost.SortingOrder, log);
		var header = OnlineUiSurfaceParts.CreateRect("Search bar", _root);
		Place(header, 0, 0, _width, 64);
		_searchBar = header.gameObject;
		_searchLabel = _ui.Label(header, "Search label", "", 21);
		_search = SearchField(header);
		_search.onValueChanged.AddListener(_ => Filter());
		_clear = _ui.Action(header, "Clear", "", () =>
		{
			_search.text = "";
			_search.ActivateInputField();
		}, 136, 46);
		Place((RectTransform)_clear.transform, _width - 136, 8, 136, 46);
		_back = _ui.Action(_root, "Back to list", "", () => Select(null), 205, 46);
		Place((RectTransform)_back.transform, 0, 8, 205, 46);
		_title = _ui.Label(_root, "Mod name", "", 24);
		_title.enableWordWrapping = false;
		_title.overflowMode = TextOverflowModes.Ellipsis;
		Place(_title.rectTransform, 224, 5, _width - 226, 54);
		Place(Fill(_root, "Divider", OnlineUiControlFactory.Gray(115)), 0, 62, _width, 3);
		_editor.gameObject.SetActive(false);
		_scroll.content = _list;
	}

	internal static ScrollRect MakeScroll(RectTransform parent, string name, float top)
	{
		var area = OnlineUiSurfaceParts.CreateRect(name, parent, typeof(ScrollRect));
		OnlineUiSurfaceParts.Stretch(area, 0, 0, top, 0);
		var scroll = area.GetComponent<ScrollRect>();
		scroll.horizontal = false;
		scroll.movementType = ScrollRect.MovementType.Clamped;
		var viewport = Fill(area, "Viewport", Color.clear, blocks: true);
		viewport.gameObject.AddComponent<RectMask2D>();
		OnlineUiSurfaceParts.Stretch(viewport, 0, OnlineUiSettingsScrollbar.GutterWidth, 0, 0);
		scroll.viewport = viewport;
		OnlineUiSettingsScrollbar.Bind(scroll, expandViewport: false);
		return scroll;
	}

	private RectTransform CreatePage(string name)
	{
		var content = OnlineUiSurfaceParts.CreateRect(name, _scroll.viewport);
		content.anchorMin = content.pivot = new Vector2(0, 1);
		content.anchorMax = Vector2.one;
		content.anchoredPosition = content.sizeDelta = Vector2.zero;
		return content;
	}

	private static TMP_InputField SearchField(RectTransform parent)
	{
		var prefab = Resources.Load<GameObject>("Special/GameSettingInt").GetComponentInChildren<TMP_InputField>(true);
		var field = Object.Instantiate(prefab, parent, false);
		field.name = "Mod search";
		field.contentType = TMP_InputField.ContentType.Standard;
		field.lineType = TMP_InputField.LineType.SingleLine;
		field.richText = false;
		field.textComponent.richText = false;
		field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
		field.characterLimit = 256;
		field.SetTextWithoutNotify("");
		if (field.placeholder != null)
		{
			field.placeholder.gameObject.SetActive(false);
		}
		return field;
	}

	internal void Tick(bool active)
	{
		if (_root.gameObject.activeSelf != active)
		{
			_nativeScroll.SetActive(!active);
			_root.gameObject.SetActive(active);
			if (active)
			{
				_wasResetVisible = _reset != null && _reset.activeSelf;
				_reset?.SetActive(false);
				_language = null;
				Select(null);
			}
			else
			{
				_reset?.SetActive(_wasResetVisible);
				_links.Close();
				_popup.DismissIfOpen();
			}
		}

		if (!active)
		{
			return;
		}
		if (_language != _page.T("tab.mods"))
		{
			_language = _page.T("tab.mods");
			_searchLabel.text = _page.T("mods.search");
			var labelWidth = Mathf.Ceil(_searchLabel.preferredWidth) + 22;
			Place(_searchLabel.rectTransform, 7, 8, labelWidth - 10, 46);
			Place((RectTransform)_search.transform, labelWidth, 8, _width - labelWidth - 148, 46);
			_clear.GetComponentInChildren<TextMeshProUGUI>(true).text = _page.T("mods.clear");
			_back.GetComponentInChildren<TextMeshProUGUI>(true).text = _page.T("mods.back");
			Filter();
		}
		if (_selected != null)
		{
			if (Input.GetMouseButtonDown(0))
			{
				_popup.CloseIfOutside(Input.mousePosition);
			}
			if (_rows.Apply(_page.Build(_selected), _width, packInline: true, popup: _popup))
			{
				_rows.Reorder();
			}
			_popup.Normalise(_scroll.viewport);
		}
	}

	private void Select(ModListing? entry)
	{
		if (_selected == null)
		{
			_offset = _list.anchoredPosition.y;
		}
		_selected = entry;
		_popup.DismissIfOpen();
		_search.DeactivateInputField();
		_scroll.StopMovement();
		_title.text = entry?.Name ?? "";
		_title.gameObject.SetActive(entry != null);
		_back.gameObject.SetActive(entry != null);
		_searchBar.SetActive(entry == null);
		_list.gameObject.SetActive(entry == null);
		_editor.gameObject.SetActive(entry != null);
		_scroll.content = entry == null ? _list : _editor;
		_scroll.content.anchoredPosition = new Vector2(0, entry == null ? _offset : 0);
	}

	private void Filter(string? focus = null)
	{
		for (var i = _list.childCount - 1; i >= 0; i--)
		{
			var child = _list.GetChild(i).gameObject;
			child.SetActive(false);
			Object.Destroy(child);
		}
		var offset = focus == null ? 0 : _list.anchoredPosition.y;
		var keyword = _search.text;
		_clear.interactable = keyword.Length != 0;
		var y = 0f;
		foreach (var mod in _page.List())
		{
			if (mod.Matches(keyword))
			{
				y += AddRow(mod, y, focus == mod.Id);
			}
		}
		if (y == 0)
		{
			var empty = _ui.Label(_list, "Empty", _page.T("mods.empty"), 24, TextAlignmentOptions.Center);
			Place(empty.rectTransform, 0, 0, _width, 150);
		}
		_list.sizeDelta = new Vector2(0, Mathf.Max(150, y));
		_offset = Mathf.Clamp(offset, 0, Mathf.Max(0, y - _scroll.viewport.rect.height));
		_list.anchoredPosition = new Vector2(0, _offset);
		_scroll.StopMovement();
	}

	private float AddRow(ModListing mod, float y, bool focus)
	{
		var row = OnlineUiSurfaceParts.CreateRect("Mod " + mod.Id, _list);
		var width = _width - 285;
		var height = 10f;
		void Line(string label, string value, float size, byte gray)
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				return;
			}
			var text = _ui.Label(row, label, value, size, TextAlignmentOptions.TopLeft);
			text.color = label == "Startup notice" ? new Color32(255, 215, 132, 255) : OnlineUiControlFactory.Gray(gray);
			var line = Mathf.Max(size + 5, Mathf.Ceil(text.GetPreferredValues(value, width, Mathf.Infinity).y) + 4);
			Place(text.rectTransform, 120, height, width, line);
			height += line;
		}
		Line("Name", mod.Name, 24, 255);
		Line("Id", mod.Id, 18, 169);
		Line("Startup notice", mod.Notice, 19, 255);
		Line("Description", mod.Description, 20, 218);
		height = Mathf.Max(120, height + 12);
		Place(row, 0, y, _width, height);
		_ui.Icon(row, mod, height / 2);
		Place(Fill(row, "Separator", OnlineUiControlFactory.Gray(79)), 0, height - 3, _width, 3);
		var linksTop = (height - 55) / 2;
		if (!mod.IsFramework)
		{
			var hasActions = mod.Website != null || mod.HasSettings;
			var top = (height - (hasActions ? 105 : 43)) / 2;
			var toggle = _ui.Action(row, "Startup", _page.T(mod.Enabled ? "mods.enabled" : "mods.disabled"), () =>
			{
				_page.SetStartup(mod.Id, !mod.Enabled);
				_scroll.StopMovement();
				Filter(mod.Id);
			}, 140, 43);
			Place((RectTransform)toggle.transform, _width - 146, top, 140, 43);
			var state = toggle.GetComponentInChildren<TextMeshProUGUI>();
			state.color = mod.Enabled ? new Color32(142, 236, 194, 255) : OnlineUiControlFactory.Gray(195);
			toggle.gameObject.AddComponent<OnlineUiHoverText>().Bind(state, _page.T("mods.startup_help"));
			if (focus)
			{
				toggle.Select();
			}
			linksTop = top + 50;
		}
		if (mod.Website != null)
		{
			Button("Website", true, _width - 146, () => _links.Request(mod.Website));
		}
		if (mod.HasSettings)
		{
			Button("Configure", false, _width - 70, () => Select(mod));
		}
		return height;

		void Button(string name, bool external, float left, Action action)
		{
			var button = _ui.Action(row, name, "", action, 64, 55);
			Place((RectTransform)button.transform, left, linksTop, 64, 55);
			_ui.Arrow(button.transform, external);
			button.gameObject.AddComponent<OnlineUiHoverText>().Bind(button.GetComponentInChildren<TextMeshProUGUI>(),
				external ? _page.T("mods.browser") + "\n" + mod.Website!.Site : _page.T("mods.settings"));
		}
	}

	public void Dispose() => _ui.Dispose();
}
