using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>Right-click a body or its displayed marker to act on that teammate.
/// The same eligibility and item-pickup checks apply to both targets.</summary>
internal sealed class OnlineUiPlayerContextMenu
{
	/// <summary>The menu's width in the surface's canvas units — the IMGUI menu's own rect.</summary>
	internal const float Width = 240f;

	/// <summary>
	/// The width every action and candidate row asks for: the panel's own width minus the content padding
	/// (<c>OnlineUiPanelView.ContentPadding</c>, 6 each side). Two reasons it is explicit rather than 0:
	/// a zero width asks the game's control for its NATURAL size, so each row hugged its own label and the
	/// frames came out ragged against the panel's backdrop (user report, 2026-10-25: "the controls are
	/// misaligned and a grey box shows behind"); and this menu's rows are a single column by design, so one
	/// width for all of them is the layout, not a coincidence.
	/// </summary>
	private const float RowWidth = Width - 12f;

	/// <summary>Every id this menu registers is namespaced, so a control of the menu and a control of the
	/// window can never be the same intent.</summary>
	private const string IdPrefix = "menu.";

	private ulong? _targetSteamId;
	private IReadOnlyList<ulong> _candidateSteamIds = [];

	/// <summary>Where the player right-clicked, in GUI space (origin top-left, Y down) — the space the
	/// IMGUI pass reads pointer events in.</summary>
	private Vector2 _position;

	internal bool IsOpen => _targetSteamId.HasValue;

	internal void Open(ulong steamId, IReadOnlyList<ulong> candidates, Vector2 guiPosition)
	{
		_targetSteamId = steamId;
		_candidateSteamIds = [.. candidates];
		_position = guiPosition;
	}

	internal void Close()
	{
		_targetSteamId = null;
		_candidateSteamIds = [];
	}

	/// <summary>
	/// The world gesture this menu answers: a right-click opens it on the nearest candidate (or closes it
	/// when the click is not near anyone), and a left-click outside it closes it. Both questions about CUO
	/// surfaces are asked of the caller, because the census is the one rule that answers them — a click
	/// inside any CUO surface belongs to that surface, never to the world menu.
	/// </summary>
	internal void HandleInput(OnlineUiContext ctx, bool pointerOverMenu, Func<bool> blockedByCuiSurface)
	{
		HandlePointer(ctx, pointerOverMenu, blockedByCuiSurface, Event.current);
	}

	private void HandlePointer(OnlineUiContext ctx, bool pointerOverMenu, Func<bool> blockedByCuiSurface, Event? evt)
	{
		if (evt == null || evt.type != EventType.MouseDown)
		{
			return;
		}

		var mouse = evt.mousePosition;
		if (evt.button == 1)
		{
			// Right-clicks inside a CUO surface belong to the UI, not the world: never open, re-target or
			// close the in-world menu from one.
			if (blockedByCuiSurface() || ctx.State.Visible || ctx.NativeTaskVisible)
			{
				return;
			}

			// The game's own order, asked before anything of ours runs: a right-press with a world ITEM under the pointer starts the game's pickup
			// (`PlayerCamera.TryPickupFromWorld` reads the `Item` layer FIRST and returns), so the menu must not answer that press at all — not open,
			// not re-target, not close. Without this, right-clicking an item that happened to lie on a teammate started the pickup and opened the menu
			// beside it (user report, 2026-10-25).
			if (ctx.WorldItemPointer is { } itemPointer && itemPointer.IsWorldItemUnderPointer(mouse.x, mouse.y))
			{
				return;
			}

			var marker = ctx.Surface?.MemberAtScreenPoint(mouse.x, Screen.height - mouse.y) ?? 0;
			if (marker != 0 && ctx.Session.IsRemoteInWorld(marker))
			{
				Open(marker, [marker], mouse);
				evt.Use();
			}
			else if (TryFindRemoteCandidatesAt(mouse, ctx, out var candidates))
			{
				Open(candidates[0], candidates, mouse);
				evt.Use();
			}
			else if (IsOpen)
			{
				Close();
				evt.Use();
			}

			return;
		}

		// The pointer-over-menu fact is the surface's own poll (the menu is a control of CUO's canvas now),
		// which is why this no longer asks a rectangle of its own.
		if (evt.button == 0 && IsOpen && !pointerOverMenu)
		{
			Close();
		}
	}

	/// <summary>
	/// The menu's model for this frame, or null while it is closed. Every action is registered under the
	/// member and action IDs, so a later button in the same slot cannot inherit an old click. The
	/// menu closes on the pick, the way the IMGUI button did.
	/// </summary>
	internal OnlineUiPanelModel? Build(OnlineUiContext ctx, Dictionary<string, Action<OnlineUiIntent>> actions)
	{
		if (_targetSteamId is not { } target)
		{
			return null;
		}

		var rows = OnlineUiMemberListDrawer.BuildRows(ctx);
		var row = rows.FirstOrDefault(r => r.SteamId == target);
		if (row is null || row.IsLocal || !row.InWorld || !ctx.Session.LocalInWorld
			|| ctx.State.Visible || ctx.NativeTaskVisible || ctx.AnchorQuery?.HasLeftPlay(target) == true)
		{
			Close();
			return null;
		}

		var page = new OnlineUiPageBuilder(ctx, actions, IdPrefix);

		// The player's name is a SECTION, not a body row: "who this acts on" has to read as the panel's heading and be separated from "what it can do",
		// otherwise the name and the first button look like one stack of equals (user report, 2026-10-25: "the player name is stuck to the buttons
		// below it, with no clear division"). The section draws the game's own heading with its divider, which is the separation the window's pages
		// already use — and it still renders, unlike the title bar's TMP label this build never parses.
		page.Section(BuildContextTitle(ctx, row));
		DrawTargetSelector(ctx, page, rows, target);

		var menuActions = OnlineUiMemberListDrawer.InteractionActions(ctx, row);
		if (menuActions.Count == 0)
		{
			page.Muted(ctx.T("member.unavailable"));
		}

		foreach (var action in menuActions)
		{
			page.Button(action.Id, action.Label, () =>
			{
				if (_targetSteamId == target && ctx.Session.IsRemoteInWorld(target))
				{
					action.Invoke();
				}
				Close();
			}, RowWidth, hoverText: action.HoverText);
		}

		return OnlineUiPanelModel.AtPoint(
			"",
			_position.x,
			Screen.height - _position.y,
			Width,
			page.Rows);
	}

	/// <summary>The selector shown only when the click was near more than one member: the current pick is
	/// marked the way a tab marks the open page.</summary>
	private void DrawTargetSelector(OnlineUiContext ctx, OnlineUiPageBuilder page, IReadOnlyList<OnlineUiMemberRow> rows, ulong selected)
	{
		if (_candidateSteamIds.Count <= 1)
		{
			return;
		}

		// One full-width row per candidate, under a muted heading, in its own block: several players inside the click radius means the menu has to ask
		// WHICH one, and that question reads as a separate step from the actions (the marks below it are answers, not commands). The old row of 70-unit
		// buttons put every candidate on one line of ragged boxes, which is half of the misalignment the user reported.
		page.Muted(ctx.T("member.select_target"));
		foreach (var candidate in _candidateSteamIds)
		{
			if (!ctx.Session.IsRemoteInWorld(candidate) || ctx.AnchorQuery?.HasLeftPlay(candidate) == true)
			{
				continue;
			}
			page.Button(
				$"target.{candidate:X}",
				ContextTitle(ctx, rows, candidate),
				() => _targetSteamId = candidate,
				RowWidth,
				selected: candidate == selected);
		}

		page.Space();
	}

	/// <summary>
	/// Which remote players the click was near. The remote clones have no colliders, so the candidates come
	/// from the authoritative entity positions projected through the camera and a radius rule of their own
	/// (<see cref="RemoteTargetPicker"/>); the picker is the Runtime's and is unchanged by the move onto the
	/// surface.
	/// </summary>
	private static bool TryFindRemoteCandidatesAt(Vector2 guiMouse, OnlineUiContext ctx, out IReadOnlyList<ulong> steamIds)
	{
		var camera = Camera.main;
		if (camera == null)
		{
			steamIds = [];
			return false;
		}

		const float radius = 48f;
		var screenTargets = new List<RemoteScreenTarget>();
		var remotePlayers = ctx.Entities.RemotePlayers;
		for (var i = 0; i < remotePlayers.Count; i++)
		{
			var remote = remotePlayers[i];
			if (remote.IsLocal || !ctx.Session.IsRemoteInWorld(remote.SteamId) || ctx.AnchorQuery?.HasLeftPlay(remote.SteamId) == true)
			{
				continue;
			}

			var world = new Vector3(remote.Position.X, remote.Position.Y, 0f);
			var screen = camera.WorldToScreenPoint(world);
			if (screen.z < 0f)
			{
				continue;
			}

			var gui = new Vector2(screen.x, Screen.height - screen.y);
			screenTargets.Add(new RemoteScreenTarget(remote.SteamId, gui.x, gui.y));
		}

		var matches = RemoteTargetPicker.Find(screenTargets, guiMouse.x, guiMouse.y, radius);
		var result = new List<ulong>(matches.Count);
		foreach (var match in matches)
		{
			result.Add(match.SteamId);
		}

		steamIds = result;
		return result.Count > 0;
	}

	private static string ContextTitle(OnlineUiContext ctx, IReadOnlyList<OnlineUiMemberRow> rows, ulong steamId)
	{
		var row = rows.FirstOrDefault(r => r.SteamId == steamId);
		return row is null ? ctx.DisplayName(steamId) : BuildContextTitle(ctx, row);
	}

	private static string BuildContextTitle(OnlineUiContext ctx, OnlineUiMemberRow row)
		=> OnlineUiMemberLabel.FormatContextTitle(row.PeerIdHex is null ? row.Name : $"{row.Name} ({row.SteamId})", row.IsDead, ctx.T("member.context_dead"));
}
