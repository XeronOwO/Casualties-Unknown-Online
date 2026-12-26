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
	private readonly List<GameObject> _hidden = [];
	private Button? _back;
	private GuestPickerInput? _opening;
	private string _original = "";
	private bool _startRunAuthorized;
	private ulong? _promptedRun;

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

	internal bool Ready(PreRunScript menu, bool tutorial, bool restoring, ulong runEpoch)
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

		EnsureBound(menu);
		if (_promptedRun != runEpoch && _portraitPage != null)
		{
			// Back dismisses this invitation until the guest opens Play or the host starts a new run.
			_promptedRun = runEpoch;
			menu.runSettingsScreen.SetActive(true);
			log.LogInformation("[Character] Host invited this guest. Waiting for a character selection.");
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
			_promptedRun = null;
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

		EnsureBound(menu);
		if (menu.runSettingsScreen.activeSelf)
		{
			RefreshCaption();
		}
	}

	private void EnsureBound(PreRunScript menu)
	{
		if (_menu == menu)
		{
			return;
		}

		Reset();
		_menu = menu;
		Bind(menu);
		RefreshCaption();
	}

	private void PreparePicker(PreRunScript menu)
	{
		if (menu.charImages.Count == 0)
		{
			return;
		}

		// Native Play enables the parent during mouse down. Prepare its children while it is still hidden.
		var page = menu.charImages[0].transform;
		var screen = menu.runSettingsScreen.transform;
		while (page.parent != null && page.parent != screen)
		{
			page = page.parent;
		}

		if (page.parent != screen)
		{
			return;
		}

		_portraitPage = page.gameObject;
		HideSettings(menu.presetsMenu);
		HideSettings(menu.customSettingsMenu);
		_opening = _portraitPage.AddComponent<GuestPickerInput>();
		_portraitPage.SetActive(true);

		void HideSettings(Transform panel)
		{
			if (panel.gameObject.activeSelf && !page.IsChildOf(panel))
			{
				_hidden.Add(panel.gameObject);
				panel.gameObject.SetActive(false);
			}
		}
	}

	private void ClosePicker()
	{
		if (_menu != null && _portraitPage != null)
		{
			// The native Back action has just hidden the portraits. Re-arm them behind the closed screen.
			_menu.runSettingsScreen.SetActive(false);
			_portraitPage.SetActive(true);
		}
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

		if (_back != null)
		{
			_back.onClick.RemoveListener(ClosePicker);
		}

		if (_opening != null)
		{
			Object.Destroy(_opening);
		}

		if (_menu != null && _portraitPage != null)
		{
			_menu.runSettingsScreen.SetActive(false);
			_portraitPage.SetActive(false);
		}

		foreach (var panel in _hidden)
		{
			if (panel != null)
			{
				panel.SetActive(true);
			}
		}

		_hidden.Clear();
		_back = null;
		_opening = null;
		_startTip = null;
		_portraitPage = null;
		_blocked.Clear();
		_caption = null;
		_tutorial = null;
		_menu = null;
		_choice.Reset();
		_promptedRun = null;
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
		PreparePicker(menu);
		foreach (var button in menu.mainCanvas.GetComponentsInChildren<Button>(true))
		{
			for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
			{
				if (_portraitPage != null && button.transform.IsChildOf(_portraitPage.transform)
					&& button.onClick.GetPersistentTarget(i) == _portraitPage
					&& button.onClick.GetPersistentMethodName(i) == nameof(GameObject.SetActive))
				{
					_back = button;
					button.onClick.AddListener(ClosePicker);
					break;
				}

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

/// <summary>The press that opened Play must never land on a newly visible portrait or confirmation.</summary>
internal sealed class GuestPickerInput : MonoBehaviour, ICanvasRaycastFilter
{
	private int _opened;

	private void OnEnable() => _opened = Time.frameCount;

	public bool IsRaycastLocationValid(Vector2 sp, Camera eventCamera) => Time.frameCount != _opened;
}
