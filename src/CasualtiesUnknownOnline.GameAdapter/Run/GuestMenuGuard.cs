using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>The native Play screen selects the guest's character. Only an invitation may load a world.</summary>
internal sealed class GuestMenuGuard(ISessionControl session, PartyReadiness party, ILocalizationService localization, ILogger<GuestMenuGuard> log)
{
	private readonly GuestCharacterChoice _choice = new();
	internal WorldSeedEntry Seed { get; } = new(localization);
	private readonly List<Selectable> _blocked = [];
	private PreRunScript? _menu;
	private AdaptiveButton? _tutorial;
	private PartyReadyButton? _ready;
	private bool _startedFromButton;
	private bool _resuming;
	private bool _backWasEnabled;
	private TMP_Text? _backText;
	private Color _backColor;
	private GameObject? _portraitPage;
	private readonly List<GameObject> _hidden = [];
	private Button? _back;
	private GuestPickerInput? _opening;
	private bool _startRunAuthorized;
	private ulong? _promptedRun;

	private bool Guest => IsGuest(session);

	private static bool IsGuest(ISessionControl current) => current.Role == SessionRole.Guest && current.HostSteamId != 0;

	internal static bool Allows(ISessionControl current, AdaptiveButton.MenuAction action) =>
		!IsGuest(current) || action != AdaptiveButton.MenuAction.Tutorial;

	private bool OnHostStartAttempt(PreRunScript menu)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive)
		{
			return true;
		}

		EnsureBound(menu);
		if (party.Waiting && !_resuming)
		{
			party.Cancel();
			RefreshCaption();
			return false;
		}

		if (!_resuming)
		{
			_startedFromButton = _ready?.Visible == true;
			party.RequestStart(PreRunScript.characterSelected);
		}
		RefreshCaption();
		return party.Commit();
	}

	internal bool OnGuestStartAttempt(PreRunScript? picker)
	{
		if (_startRunAuthorized)
		{
			_startRunAuthorized = false;
			return true;
		}

		if (!Guest)
		{
			return picker == null || (party.Waiting || Seed.Validate(picker)) && OnHostStartAttempt(picker);
		}

		if (picker != null && picker == PreRunScript.instance
			&& _choice.Confirm(PreRunScript.characterSelected, picker.charImages.Count > 0 && picker.charImages[0].gameObject.activeInHierarchy))
		{
			log.LogInformation("[Character] Guest confirmed character {Index}; waiting for the host's world.", PreRunScript.characterSelected);
			party.Report(PreRunScript.characterSelected);
			RefreshCaption();
		}

		return false;
	}

	internal bool Ready(PreRunScript menu, bool tutorial, bool restoring, ulong runEpoch, bool freshRun)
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

		// A changed portrait can cross the final host packet. Load exactly the confirmed seat.
		var character = party.Character(session.LocalSteamId);
		if (freshRun && !tutorial && party.Committed && character != CharacterIndex.Unknown)
		{
			PreRunScript.characterSelected = character;
			return true;
		}

		if (!_choice.NeedsPicker(PreRunScript.characterSelected, tutorial, restoring))
		{
			return true;
		}

		EnsureBound(menu);
		if (_promptedRun != runEpoch && _portraitPage != null)
		{
			// A late join can still be dismissed. The party chose before a fresh group entry.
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
		if (menu != null)
		{
			Seed.Update(menu, Guest, party.Waiting);
		}
		if (!session.SessionActive || (!Guest && session.Role != SessionRole.Host) || menu == null)
		{
			if (_menu is not null)
			{
				Reset();
			}

			return;
		}

		if (HarmonyTraverse.HasStartedLoading(menu))
		{
			if (party.Open)
			{
				party.Reset();
			}
			return;
		}

		EnsureBound(menu);
		if (Guest)
		{
			UpdateGuest(menu);
		}
		else if (party.Waiting)
		{
			if ((_startedFromButton && _ready?.Visible != true)
				|| party.Character(session.LocalSteamId) != PreRunScript.characterSelected)
			{
				party.Cancel();
			}
			else if (party.CanStart)
			{
				_resuming = true;
				try
				{
					menu.StartRun();
				}
				finally
				{
					_resuming = false;
				}
				return;
			}
		}

		if (menu.runSettingsScreen.activeSelf)
		{
			RefreshCaption();
		}
	}

	private void UpdateGuest(PreRunScript menu)
	{
		var needsChoice = _choice.NeedsPicker(PreRunScript.characterSelected, false, false);
		party.Report(needsChoice ? CharacterIndex.Unknown : PreRunScript.characterSelected);
		var required = party.Waiting;
		if (_back != null && _backWasEnabled && _back.interactable == required)
		{
			_back.interactable = !required;
			if (_backText != null)
			{
				_backText.color = required ? Color.Lerp(_backColor, Color.black, .55f) : _backColor;
			}
		}
		if (!required || _portraitPage == null || (menu.contentWarning != null && menu.contentWarning.activeSelf))
		{
			return;
		}

		if (needsChoice && !HarmonyTraverse.HasWorld)
		{
			if (ScrollableText.textExists)
			{
				ScrollableText.ForceClose();
			}
			if (!_portraitPage.activeSelf || !menu.runSettingsScreen.activeSelf)
			{
				_portraitPage.SetActive(true);
				menu.runSettingsScreen.SetActive(true);
			}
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
		if (!Guest)
		{
			party.OpenHostMenu();
		}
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
			_menu.runSettingsScreen.SetActive(party.Waiting);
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

		_ready?.Restore();
		_ready = null;

		if (_back != null)
		{
			_back.onClick.RemoveListener(ClosePicker);
			_back.interactable = _backWasEnabled;
			if (_backText != null)
			{
				_backText.color = _backColor;
			}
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
		_backText = null;
		_opening = null;
		_portraitPage = null;
		_blocked.Clear();
		_tutorial = null;
		_menu = null;
		_choice.Reset();
		_promptedRun = null;
		_startRunAuthorized = false;
	}

	private void Bind(PreRunScript menu)
	{
		if (Guest)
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
		}
		foreach (var button in menu.mainCanvas.GetComponentsInChildren<Button>(true))
		{
			for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
			{
				if (_portraitPage != null && button.transform.IsChildOf(_portraitPage.transform)
					&& button.onClick.GetPersistentTarget(i) == _portraitPage
					&& button.onClick.GetPersistentMethodName(i) == nameof(GameObject.SetActive))
				{
					_back = button;
					_backWasEnabled = button.interactable;
					_backText = button.GetComponentInChildren<TMP_Text>(true);
					if (_backText != null)
					{
						_backColor = _backText.color;
					}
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
						if (_ready == null && button.transform.IsChildOf(menu.runSettingsScreen.transform)
							&& button.GetComponentInChildren<TMP_Text>(true) is { } caption)
						{
							_ready = new PartyReadyButton(button, caption);
						}
						break;
					case nameof(PreRunScript.ToggleSaveMenu):
					case nameof(PreRunScript.LoadRun):
					case nameof(PreRunScript.StartTutorial):
					case nameof(PreRunScript.ToggleCustomSettings):
					case nameof(PreRunScript.ApplyPreset):
					case nameof(PreRunScript.PasteFromClipboard):
						if (Guest)
						{
							Block(button);
						}
						break;
				}
			}
		}

		if (!Guest)
		{
			return;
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

	private void RefreshCaption() =>
		_ready?.Refresh(session, party, localization, _choice.IsConfirmed(PreRunScript.characterSelected));
}
