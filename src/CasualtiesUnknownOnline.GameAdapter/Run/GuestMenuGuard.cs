using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;
using Microsoft.Extensions.Logging;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Run;

/// <summary>
/// Guest menu lock: while a guest is bound to a lobby the start screen is
/// host-only — the run-start entries (StartRun/LoadRun/StartTutorial) refuse
/// unauthorised calls and the menu's entry buttons are disabled, so a guest
/// can only enter a world on the host's WorldJoin instruction.
/// </summary>
internal sealed class GuestMenuGuard(
	ISessionControl session,
	ILogger<GuestMenuGuard> log)
{
	private readonly ISessionControl _session = session;
	private readonly ILogger<GuestMenuGuard> _log = log;

	/// <summary>Set right before the WorldJoin-triggered StartRun, consumed by the run-start gate.</summary>
	private bool _startRunAuthorized;

	/// <summary>Guest-in-session: menu buttons that open the start screen / enter a world.</summary>
	private readonly List<Button> _blockedButtons = [];

	/// <summary>Gate for every run-start entry (StartRun/LoadRun/StartTutorial) — returns false to block. A guest may only enter the world on the host's instruction (WorldJoin): starting on its own would create a world the host does not know.</summary>
	internal bool OnGuestStartAttempt()
	{
		if (_startRunAuthorized)
		{
			_startRunAuthorized = false;
			return true;
		}

		if (_session.Role == SessionRole.Guest && _session.HostSteamId != 0)
		{
			_log.LogWarning("A guest cannot start a run on its own — wait for the host to enter the world.");
			return false;
		}

		return true;
	}

	/// <summary>Authorize one native entry during WorldJoin, without leaving a manual start authorized when a patch refused the call.</summary>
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
		}
	}

	/// <summary>Pump: disable the menu's start-screen/entry buttons for a lobby-bound guest, restore them otherwise.</summary>
	internal void Update()
	{
		var blocking = _session.Role == SessionRole.Guest && _session.HostSteamId != 0;

		var pre = PreRunScript.instance;
		if (pre != null || !HarmonyTraverse.HasWorld) // Unity object — ==
		{
			UpdateRunEntryButtons(blocking);
		}

		if (!blocking)
		{
			// Lobby binding gone — restore anything we disabled (the menu may
			// be reused for solo play) and drop the scan cache.
			foreach (var btn in _blockedButtons)
			{
				if (btn != null && !btn.interactable) // Unity object — ==
				{
					btn.interactable = true;
				}
			}

			_blockedButtons.Clear();
			return;
		}

		if (pre == null) // Unity object — == (menu not loaded)
		{
			return;
		}

		EnsureBlockedButtons(pre);
		foreach (var btn in _blockedButtons)
		{
			if (btn != null && btn.interactable) // Unity object — ==
			{
				btn.interactable = false;
			}
		}

		if (pre.runSettingsScreen != null && pre.runSettingsScreen.activeSelf) // Unity object — ==
		{
			pre.runSettingsScreen.SetActive(false); // backstop: any non-button open path
		}
	}

	private static void UpdateRunEntryButtons(bool blocking)
	{
		foreach (var ab in Object.FindObjectsOfType<AdaptiveButton>())
		{
			if (ab == null) // Unity object — ==
			{
				continue;
			}

			if (ab.action is AdaptiveButton.MenuAction.Play or AdaptiveButton.MenuAction.Tutorial)
			{
				if (ab.enabled == blocking)
				{
					ab.enabled = !blocking;
				}
			}
		}
	}

	private void EnsureBlockedButtons(PreRunScript pre)
	{
		// Cache validity: the menu scene rebuilds the buttons on reload — the
		// cached list is dead once every entry is a destroyed object.
		if (_blockedButtons.Count > 0 && _blockedButtons.Any(b => b != null))
		{
			return;
		}

		_blockedButtons.Clear();
		foreach (var btn in Object.FindObjectsOfType<Button>())
		{
			if (btn == null) // Unity object — ==
			{
				continue;
			}

			for (var i = 0; i < btn.onClick.GetPersistentEventCount(); i++)
			{
				var target = btn.onClick.GetPersistentTarget(i);
				var method = btn.onClick.GetPersistentMethodName(i);
				// The button that opens the start screen (scene-wired
				// SetActive on runSettingsScreen) and the world entries.
				if ((target is GameObject go && go == pre.runSettingsScreen)
					|| (target is PreRunScript && method is "StartRun" or "ToggleSaveMenu" or "LoadRun" or "StartTutorial"))
				{
					_blockedButtons.Add(btn);
					break;
				}
			}
		}
	}
}
