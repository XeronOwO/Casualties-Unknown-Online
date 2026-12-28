using System;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using Microsoft.Extensions.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.OnlineUi;

/// <summary>SettingsMenu is created on demand in both the main menu and the pause menu.</summary>
internal sealed class NativeModSettingsSurface(ILogger<NativeModSettingsSurface> log) : IModSettingsSurface, IDisposable
{
	private SettingsMenu? _menu;
	private Button? _tab;
	private TextMeshProUGUI? _caption;
	private ModMenuContent? _content;

	public bool IsActive => _tab != null && _menu != null && _tab.image.sprite == _menu.buttonOpen;

	public void Tick(IModSettingsPage page)
	{
		var menu = SettingsMenu.instance;
		if (!ReferenceEquals(_menu, menu) || (_content != null && menu == null))
		{
			Dispose();
			_menu = menu;
			if (menu != null && menu.buttons.Count >= 2 && menu.content != null)
			{
				try
				{
					InstallTab(menu, page);
				}
				catch (Exception ex)
				{
					log.LogError(ex, "Could not attach the Mods tab to the settings menu.");
				}
			}
		}

		if (_caption != null && _content != null)
		{
			var title = page.T("tab.mods");
			if (_caption.text != title)
			{
				_caption.text = title;
			}
			_content.Tick(IsActive);
		}
	}

	private void InstallTab(SettingsMenu menu, IModSettingsPage page)
	{
		var index = menu.buttons.Count;
		var first = (RectTransform)menu.buttons[0].transform;
		var last = (RectTransform)menu.buttons[index - 1].transform;
		var scroll = menu.content.GetComponentInParent<ScrollRect>();
		if (scroll == null || first.parent is not RectTransform panel)
		{
			return;
		}
		_content = new ModMenuContent(panel, scroll, page, log);
		var button = Object.Instantiate(menu.buttons[index - 1], panel, false);
		button.name = "CUO Mods Tab";
		button.onClick = new Button.ButtonClickedEvent();
		button.onClick.AddListener(() => menu.SelectTab(index));
		button.image.sprite = menu.buttonClosed;
		_caption = button.GetComponentInChildren<TextMeshProUGUI>();
		_tab = button;
		var pitch = (last.anchoredPosition.x - first.anchoredPosition.x) / (index - 1);
		var gap = pitch - first.rect.width;
		var left = first.anchoredPosition.x - first.rect.width / 2f;
		var step = pitch * index / (index + 1);
		menu.buttons.Add(button);
		for (var i = 0; i < menu.buttons.Count; i++)
		{
			var rect = (RectTransform)menu.buttons[i].transform;
			rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, step - gap);
			rect.anchoredPosition = new Vector2(left + step * i + (step - gap) / 2f, rect.anchoredPosition.y);
		}
	}

	public void Dispose()
	{
		_content?.Dispose();
		_content = null;
		_tab = null;
		_caption = null;
		_menu = null;
	}
}
