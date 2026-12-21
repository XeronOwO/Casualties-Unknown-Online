using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using Microsoft.Extensions.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>The native Play screen selects the guest's character. Only an invitation may load a world.</summary>
internal sealed class GuestMenuGuard(ISessionControl session, ILocalizationService localization, ILogger<GuestMenuGuard> log)
{
	private readonly GuestCharacterChoice _choice = new();
	private readonly List<Selectable> _blocked = [];
	private PreRunScript? _menu;
	private AdaptiveButton? _tutorial;
	private TMP_Text? _caption;
	private UITooltip? _startTip;
	private GameObject? _portraitPage;
	private bool _showing;
	private string _original = "";
	private bool _startRunAuthorized;
	private bool _prompted;

	private bool Guest => IsGuest(session);

	private static bool IsGuest(ISessionControl current) => current.Role == SessionRole.Guest && current.HostSteamId != 0;

	internal static bool Allows(ISessionControl current, AdaptiveButton.MenuAction action) =>
		!IsGuest(current) || action != AdaptiveButton.MenuAction.Tutorial;

	internal bool OnGuestStartAttempt(PreRunScript? picker)
	{
		if (_startRunAuthorized)
		{
			_startRunAuthorized = false;
			return true;
		}

		if (!Guest)
		{
			return true;
		}

		if (picker != null && picker == PreRunScript.instance
			&& _choice.Confirm(PreRunScript.characterSelected, picker.charImages.Count > 0 && picker.charImages[0].gameObject.activeInHierarchy))
		{
			log.LogInformation("[Character] Guest confirmed character {Index}; waiting for the host's world.", PreRunScript.characterSelected);
			RefreshCaption();
		}

		return false;
	}

	internal bool Ready(PreRunScript menu, bool tutorial, bool restoring)
	{
		if (!Guest || (menu.contentWarning != null && menu.contentWarning.activeSelf))
		{
			return false;
		}

		// The title lore can outlive its menu. A world invitation must never close in-world text.
		if (ScrollableText.textExists && !HarmonyTraverse.HasWorld)
		{
			ScrollableText.ForceClose();
		}

		if (!_choice.NeedsPicker(PreRunScript.characterSelected, tutorial, restoring))
		{
			return true;
		}

		menu.runSettingsScreen.SetActive(true);
		if (!_showing)
		{
			ShowPortraits(menu);
		}

		if (!_prompted && _showing)
		{
			_prompted = true;
			log.LogInformation("[Character] Host invited this guest; waiting for a character selection.");
		}

		return false;
	}

	internal void FollowHostStart(PreRunScript menu, bool tutorial)
	{
		_startRunAuthorized = true;
		try
		{
			if (tutorial)
			{
				menu.StartTutorial();
			}
			else
			{
				menu.StartRun();
			}
		}
		finally
		{
			_startRunAuthorized = false;
			_choice.OnEntry(HarmonyTraverse.HasStartedLoading(menu));
			_prompted = false;
		}
	}

	internal void Update()
	{
		var menu = PreRunScript.instance;
		if (!Guest || menu == null)
		{
			if (_menu is not null)
			{
				Reset();
			}

			return;
		}

		if (_menu != menu)
		{
			Reset();
			_menu = menu;
			Bind(menu);
		}

		if (!menu.runSettingsScreen.activeSelf)
		{
			_showing = false;
		}
		else if (!_showing)
		{
			ShowPortraits(menu);
		}
		else if (_portraitPage != null && !_portraitPage.activeSelf)
		{
			// Native Back closes the portrait page. A guest has no preset page to go back to.
			menu.runSettingsScreen.SetActive(false);
			_showing = false;
		}
		else
		{
			RefreshCaption();
		}
	}

	private bool ShowPortraits(PreRunScript menu)
	{
		if (menu.charImages.Count == 0)
		{
			return false;
		}

		// Find the page that the native Next button toggles, without a localized caption or path.
		var page = menu.charImages[0].transform;
		var screen = menu.runSettingsScreen.transform;
		while (page.parent != null && page.parent != screen)
		{
			page = page.parent;
		}

		if (page.parent != screen)
		{
			return false;
		}

		_portraitPage = page.gameObject;
		_portraitPage.SetActive(true);
		foreach (var image in menu.charImages)
		{
			image.gameObject.SetActive(true);
		}

		_showing = menu.charImages[0].gameObject.activeInHierarchy;
		if (_showing)
		{
			RefreshCaption();
		}

		return _showing;
	}

	internal void Reset()
	{
		foreach (var control in _blocked)
		{
			if (control != null)
			{
				control.interactable = true;
			}
		}

		if (_tutorial != null)
		{
			_tutorial.enabled = true;
		}

		if (_caption != null)
		{
			_caption.text = _original;
		}

		if (_startTip != null)
		{
			_startTip.enabled = true;
		}

		if (_showing && _menu != null && _portraitPage != null)
		{
			_portraitPage.SetActive(false);
			_menu.runSettingsScreen.SetActive(false);
		}

		_startTip = null;
		_portraitPage = null;
		_showing = false;
		_blocked.Clear();
		_caption = null;
		_tutorial = null;
		_menu = null;
		_choice.Reset();
		_prompted = false;
		_startRunAuthorized = false;
	}

	private void Bind(PreRunScript menu)
	{
		foreach (var entry in Object.FindObjectsOfType<AdaptiveButton>())
		{
			if (!Allows(session, entry.action))
			{
				_tutorial = entry;
				entry.enabled = false;
			}
		}

		Block(menu.loadButton);
		foreach (var button in menu.mainCanvas.GetComponentsInChildren<Button>(true))
		{
			for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
			{
				if (button.onClick.GetPersistentTarget(i) != menu)
				{
					continue;
				}

				switch (button.onClick.GetPersistentMethodName(i))
				{
					case nameof(PreRunScript.StartRun):
						_caption = button.GetComponentInChildren<TMP_Text>(true);
						_original = _caption == null ? "" : _caption.text;
						var tip = button.GetComponent<UITooltip>();
						if (tip != null && tip.enabled)
						{
							_startTip = tip;
							tip.enabled = false;
						}
						break;
					case nameof(PreRunScript.ToggleSaveMenu):
					case nameof(PreRunScript.LoadRun):
					case nameof(PreRunScript.StartTutorial):
					case nameof(PreRunScript.ToggleCustomSettings):
					case nameof(PreRunScript.ApplyPreset):
					case nameof(PreRunScript.PasteFromClipboard):
						Block(button);
						break;
				}
			}
		}

		foreach (var control in menu.customSettingsMenu.GetComponentsInChildren<Selectable>(true))
		{
			Block(control);
		}
	}

	private void Block(Selectable? control)
	{
		if (control != null && control.interactable)
		{
			_blocked.Add(control);
			control.interactable = false;
		}
	}

	private void RefreshCaption()
	{
		if (_caption != null)
		{
			var text = localization.T(_choice.IsConfirmed(PreRunScript.characterSelected) ? "character.wait" : "character.confirm");
			if (_caption.text != text)
			{
				_caption.text = text;
			}
		}
	}
}
