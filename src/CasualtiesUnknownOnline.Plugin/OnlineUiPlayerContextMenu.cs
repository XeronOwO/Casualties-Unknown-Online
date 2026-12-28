using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>Right-click a visible teammate to act on that body. Pickups retain priority.</summary>
internal sealed class OnlineUiPlayerContextMenu
{
	/// <summary>The menu's width in the surface's canvas units — the IMGUI menu's own rect.</summary>
	internal const float Width = 240f;

	/// <summary>Fill the single column between the two six-unit insets.</summary>
	private const float RowWidth = Width - 12f;

	/// <summary>Every id this menu registers is namespaced, so a control of the menu and a control of the
	/// window can never be the same intent.</summary>
	private const string IdPrefix = "menu.";

	private ulong? _targetSteamId;
	private IReadOnlyList<RemoteScreenTarget> _hits = [];

	/// <summary>Where the player right-clicked, in GUI space (origin top-left, Y down) — the space the
	/// IMGUI pass reads pointer events in.</summary>
	private Vector2 _position;

	internal bool IsOpen => _targetSteamId.HasValue;

	internal void Close()
	{
		_targetSteamId = null;
		_hits = [];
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

			// PlayerCamera.TryPickupFromWorld gets first use of a right-click over an item.
			if (ctx.WorldItemPointer is { } itemPointer && itemPointer.IsWorldItemUnderPointer(mouse.x, mouse.y))
			{
				return;
			}

			var hits = FindRemoteTargetsAt(mouse, ctx);
			if (hits.Count > 0)
			{
				_hits = hits;
				_targetSteamId = hits[0].SteamId;
				_position = mouse;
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
			evt.Use();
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
			|| ctx.State.Visible || ctx.NativeTaskVisible || !CanTarget(ctx, target, out _))
		{
			Close();
			return null;
		}

		var page = new OnlineUiPageBuilder(ctx, actions, IdPrefix);

		if (_hits.Count < 2 || !DrawOverlappingBodies(ctx, page, rows, target))
		{
			page.Section(BuildContextTitle(ctx, row));
		}

		var menuActions = OnlineUiMemberListDrawer.InteractionActions(ctx, row);
		if (menuActions.Count == 0)
		{
			page.Muted(ctx.T("member.unavailable"));
		}

		foreach (var action in menuActions)
		{
			page.Button(action.Id, action.Label, () =>
			{
				if (_targetSteamId == target && !ctx.State.Visible && !ctx.NativeTaskVisible && CanTarget(ctx, target, out _))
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

	/// <summary>Only the original hits can be chosen. Never substitute another teammate after departure.</summary>
	private bool DrawOverlappingBodies(OnlineUiContext ctx, OnlineUiPageBuilder page, IReadOnlyList<OnlineUiMemberRow> rows, ulong target)
	{
		var remaining = _hits.Where(hit => CanTarget(ctx, hit.SteamId, out _)).ToArray();
		_hits = remaining;
		if (remaining.Length < 2)
		{
			return false;
		}

		page.Muted(ctx.T("member.select_target"));
		foreach (var hit in remaining)
		{
			var id = hit.SteamId;
			var row = rows.FirstOrDefault(entry => entry.SteamId == id);
			if (row is null)
			{
				continue;
			}
			var prefix = row.PeerIdHex is null ? "" : OnlineUiMemberLabel.ShortId(id, rows.Select(member => member.SteamId)) + " ";
			var title = prefix + (row.IsDead ? ctx.T("member.context_dead") + " " : "") + row.Name;
			var fullName = row.PeerIdHex is null ? row.Name : $"{row.Name} ({id})";
			page.Button($"target.{id:X}", title, () =>
			{
				if (_targetSteamId == target && CanTarget(ctx, id, out _))
				{
					_targetSteamId = id;
				}
			}, RowWidth, selected: id == target, hoverText: fullName);
		}
		page.Space();
		return true;
	}

	private static bool CanTarget(OnlineUiContext ctx, ulong id, out RemoteScreenTarget target)
	{
		target = default;
		return ctx.Session.LocalInWorld && !ctx.IsSpectator && ctx.Entities.LocalPlayer is { Alive: true, Conscious: true, Sleeping: false }
			&& ctx.Session.IsRemoteInWorld(id)
			&& ctx.AnchorQuery?.TryGetRemoteBodyBounds(id, out target) == true
			&& ctx.Visibility?.HasLineOfSight(ctx.Session.LocalSteamId, id) != false;
	}

	private static IReadOnlyList<RemoteScreenTarget> FindRemoteTargetsAt(Vector2 guiMouse, OnlineUiContext ctx)
	{
		var screenTargets = new List<RemoteScreenTarget>();
		foreach (var remote in ctx.Entities.RemotePlayers)
		{
			if (!remote.IsLocal && CanTarget(ctx, remote.SteamId, out var target))
			{
				screenTargets.Add(target);
			}
		}

		return RemoteTargetPicker.Find(screenTargets, guiMouse.x, guiMouse.y);
	}

	private static string BuildContextTitle(OnlineUiContext ctx, OnlineUiMemberRow row)
		=> OnlineUiMemberLabel.FormatContextTitle(row.PeerIdHex is null ? row.Name : $"{row.Name} ({row.SteamId})", row.IsDead, ctx.T("member.context_dead"));
}
