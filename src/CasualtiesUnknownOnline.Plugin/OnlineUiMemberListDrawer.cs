using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.OnlineUi;
using CasualtiesUnknownOnline.Runtime.Session;
using UnityEngine;

namespace CasualtiesUnknownOnline;

/// <summary>
/// The member card: the identity/status line and the interaction buttons that apply, for one projected
/// member row. The eligibility lives in <see cref="OnlineUiMemberProjection"/> and the card only
/// presents it.
///
/// <para>
/// The information-only Players page uses <see cref="BuildRosterRows"/> and never calls the action-card
/// renderer. The Quick Panel renders cooperative interactions, while the Admin page renders moderation and
/// permission controls. Each action family answers its eligibility once (<see cref="AdminActions"/>,
/// <see cref="InteractionActions"/>) and hands the result to its owning surface.
/// </para>
///
/// <para>
/// In the model path every action button is registered under an id naming the member and the action, so
/// the intent that comes back addresses exactly one button of one card: a click on a card the roster has
/// since rebuilt is dropped by the window rather than applied to whoever took that member's place.
/// </para>
/// </summary>
internal static class OnlineUiMemberListDrawer
{
	private const float AdminButtonWidth = 58f;
	private const float ItemButtonWidth = 180f;
	private const float BackpackButtonWidth = 130f;

	internal static IReadOnlyList<OnlineUiMemberRow> BuildRows(OnlineUiContext ctx)
	{
		IReadOnlyList<ulong> lobbyMembers = ctx.IpDirectActive
			? [ctx.Session.LocalSteamId, .. ctx.Session.Members.Select(m => m.SteamId)]
			: ctx.Steam.GetLobbyMembers();
		var lobbyOwner = ctx.IpDirectActive ? ctx.Session.HostSteamId : ctx.Steam.GetLobbyOwner();
		return OnlineUiMemberProjection.Build(
			localSteamId: ctx.Session.LocalSteamId,
			lobbyOwner: lobbyOwner,
			lobbyMembers: lobbyMembers,
			members: ctx.Session.Members,
			displayName: ctx.DisplayName,
			getVitals: id => ctx.Vitals.TryGet(id, out var v) ? v : null,
			getInventory: id => ctx.Inventory.TryGet(id, out var inv) ? inv : null,
			playerInteraction: ctx.PlayerInteraction,
			hostBan: ctx.HostBan,
			hostCheat: ctx.HostCheat,
			canAdmin: ctx.Session.Role == SessionRole.Host && ctx.Session.SessionActive,
			localInWorld: ctx.Session.LocalInWorld,
			sessionActive: ctx.Session.SessionActive,
			watchingSteamId: ctx.WatchingSteamId,
			spectatorMode: ctx.CanWatch,
			hasLeftPlay: id => ctx.AnchorQuery?.HasLeftPlay(id) == true,
			// The card is a presentation of the rule in force: the host's own config on a host, and on
			// a member ONLY the announced set — no announcement means no local refusal (decision 263).
			remoteBackpackDenied: ctx.Session.Role == SessionRole.Host
				? ctx.HostRules.RemoteBackpackAccess == RemoteBackpackAccess.Deny
				: ctx.AnnouncedRules.Current?.RemoteBackpackAccess == RemoteBackpackAccess.Deny,
			reviveFromTrader: ctx.HostRules.ReviveFromTrader,
			permadeath: ctx.HostRules.Permadeath,
			hasLineOfSight: ctx.Visibility is null
				? null
				: id => ctx.Visibility!.HasLineOfSight(ctx.Session.LocalSteamId, id),
			getColor: ctx.PlayerColor);
	}

	internal static IReadOnlyList<OnlineUiMemberRow> BuildRosterRows(OnlineUiContext ctx)
	{
		IReadOnlyList<ulong> lobbyMembers = ctx.IpDirectActive
			? [ctx.Session.LocalSteamId, .. ctx.Session.Members.Select(member => member.SteamId)]
			: ctx.Steam.GetLobbyMembers();
		var lobbyOwner = ctx.IpDirectActive ? ctx.Session.HostSteamId : ctx.Steam.GetLobbyOwner();
		return OnlineUiRosterProjection.Build(
			ctx.Session.LocalSteamId,
			lobbyOwner,
			lobbyMembers,
			ctx.Session.Members,
			ctx.DisplayName,
			ctx.PlayerColor,
			ctx.Session.SessionActive,
			ctx.Session.LocalInWorld);
	}

	/// <summary>The card's identity line: the name in the member's own colour, plus the local/host tag. The
	/// colour is the one the session carries — four channels of it, so a marker its owner made translucent
	/// reads the same here as it does in the world (the eight-digit tag form the page's own status lines
	/// already use).</summary>
	internal static string Identity(OnlineUiContext ctx, OnlineUiMemberRow row)
	{
		var tags = (row.IsHost ? ctx.T("member.host") : "") + (row.IsLocal ? ctx.T("member.you") : "");
		var colorHex = ColorUtility.ToHtmlStringRGBA(new Color(row.Color.R, row.Color.G, row.Color.B, row.Color.A));
		var id = row.PeerIdHex is null ? "" : $" ({row.SteamId})";
		return $"<color=#{colorHex}>{row.Name}{id}{tags}</color>";
	}

	internal static string RosterStatus(OnlineUiContext ctx, OnlineUiMemberRow row)
	{
		var state = ctx.T(row.InWorld ? "member.status_in_world" : "member.status_menu");
		if (!row.IsLocal)
		{
			state = ctx.T(row.Handshaken ? "member.status_handshake" : "member.status_no_handshake") + ", " + state;
		}

		return row.RttMs >= 0f ? state + $", {row.RttMs:F0} ms" : state;
	}

	internal static string LocalCheatStatus(OnlineUiContext ctx, ulong peerId)
	{
		var enabled = ctx.AnnouncedRules.Current?.AllowMemberCheatVerbs;
		var granted = ctx.AnnouncedCheats.GrantFor(peerId);
		if (enabled is null || granted is null)
		{
			return ctx.T("admin.cheat.waiting");
		}

		var status = granted.Value ? ctx.T("admin.cheat.granted") : ctx.T("admin.cheat.ungranted");
		return enabled.Value ? status : status + "   |   " + ctx.T("admin.cheat.switch_off");
	}

	internal static string CheatStatus(OnlineUiContext ctx, OnlineUiMemberRow row)
	{
		var state = (row.IsCheatGranted, row.IsCheatWhitelisted) switch
		{
			(true, true) => ctx.T("admin.cheat.granted_whitelisted"),
			(true, false) => ctx.T("admin.cheat.granted_only"),
			(false, true) => ctx.T("admin.cheat.whitelisted"),
			_ => ctx.T("admin.cheat.neither"),
		};
		return ctx.HostRules.AllowMemberCheatVerbs
			? state
			: state + "   |   " + ctx.T("admin.cheat.switch_off");
	}

	/// <summary>The card's status line: handshake, world state, RTT, vitals, inventory and the flags.</summary>
	internal static string Status(OnlineUiContext ctx, OnlineUiMemberRow row)
	{
		var state = ctx.T(row.InWorld ? "member.status_in_world" : "member.status_menu");
		if (!row.IsLocal)
		{
			state = ctx.T(row.Handshaken ? "member.status_handshake" : "member.status_no_handshake") + ", " + state;
		}

		if (row.RttMs >= 0f)
		{
			state += $", {row.RttMs:F0} ms";
		}

		if (row.Vitals is { } vitals)
		{
			state += "   |   " + vitals.ToShortString(ctx.Localization);
		}

		if (row.ItemCount is { } count)
		{
			state += "   |   " + ctx.F("member.status_items", count);
		}

		if (row.IsDead)
		{
			state += ctx.T("member.status_dead");
		}
		else if (row.IsUnconscious)
		{
			state += ctx.T("member.status_unconscious");
		}

		if (row.IsCarryingSomeone)
		{
			state += ctx.T("member.status_carrying");
		}

		if (row.IsCarried)
		{
			state += ctx.T("member.status_carried");
		}

		if (row.IsBanned)
		{
			state += ctx.T("member.banned");
		}

		if (!string.IsNullOrEmpty(row.PeerIdHex))
		{
			state += ctx.F("member.peer_id", row.PeerIdHex);
		}

		return state;
	}

	/// <summary>The host's admin buttons for this member, in order.</summary>
	internal static IReadOnlyList<OnlineUiMemberAction> AdminActions(OnlineUiContext ctx, OnlineUiMemberRow row)
	{
		var actions = new List<OnlineUiMemberAction>(4);
		if (row.CanKick)
		{
			actions.Add(new OnlineUiMemberAction(
				$"member.kick.{row.SteamId:X}",
				ctx.T("member.kick"),
				AdminButtonWidth,
				() => ctx.KickMember?.Invoke(row.SteamId),
				ctx.T("admin.kick_help")));
		}

		if (row.CanBan)
		{
			actions.Add(new OnlineUiMemberAction(
				$"member.ban.{row.SteamId:X}",
				ctx.T("member.ban"),
				AdminButtonWidth,
				() => ctx.BanMember?.Invoke(row.SteamId),
				ctx.T("admin.ban_help")));
		}

		if (row.CanKick && row.Handshaken && ctx.HostCheat.CanManage(row.SteamId))
		{
			var restore = ctx.IpDirectActive ? ctx.T("admin.cheat.direct_help") : ctx.T("admin.cheat.steam_help");
			if (row.IsCheatGranted)
			{
				actions.Add(new OnlineUiMemberAction(
					$"member.cheat.deop.{row.SteamId:X}",
					ctx.T("admin.cheat.revoke"),
					140f,
					() => InvokeCheatPermissionAction(ctx, ctx.RevokeCheat, row.SteamId),
					ctx.T("admin.cheat.revoke_help") + " " + restore));
			}
			else
			{
				actions.Add(new OnlineUiMemberAction(
					$"member.cheat.op.{row.SteamId:X}",
					ctx.T("admin.cheat.grant"),
					140f,
					() => InvokeCheatPermissionAction(ctx, ctx.GrantCheat, row.SteamId),
					ctx.T("admin.cheat.grant_help") + " " + restore));
			}

			if (row.IsCheatWhitelisted)
			{
				actions.Add(new OnlineUiMemberAction(
					$"member.cheat.unwhitelist.{row.SteamId:X}",
					ctx.T("admin.cheat.unwhitelist"),
					160f,
					() => InvokeCheatPermissionAction(ctx, ctx.RemoveCheatWhitelist, row.SteamId),
					ctx.T("admin.cheat.unwhitelist_help") + " " + restore));
			}
			else
			{
				actions.Add(new OnlineUiMemberAction(
					$"member.cheat.whitelist.{row.SteamId:X}",
					ctx.T("admin.cheat.whitelist"),
					160f,
					() => InvokeCheatPermissionAction(ctx, ctx.AddCheatWhitelist, row.SteamId),
					ctx.T("admin.cheat.whitelist_help") + " " + restore));
			}
		}

		return actions;
	}

	private static void InvokeCheatPermissionAction(OnlineUiContext ctx, Func<ulong, bool>? action, ulong steamId)
	{
		if (action?.Invoke(steamId) != true)
		{
			ctx.Notify?.Invoke(ctx.T("admin.cheat.change_failed"));
		}
	}

	/// <summary>
	/// The interaction buttons for this member, in order: the carry/heal/push family, the explicit item
	/// transfers, the native medical surface and the remote backpack.
	/// </summary>
	internal static IReadOnlyList<OnlineUiMemberAction> InteractionActions(OnlineUiContext ctx, OnlineUiMemberRow row)
	{
		var steamId = row.SteamId;
		var actions = new List<OnlineUiMemberAction>(12);
		// Offer only the targets admitted by the current observation policy.
		if (row.IsWatched)
		{
			// The watched row carries the KrokMP-aligned controls: step to the neighbour, and the free camera's
			// toggle, beside the way out. Cycling walks the lobby order the host resolved for this client.
			actions.Add(new OnlineUiMemberAction(
				$"member.watch.prev.{steamId:X}", ctx.T("member.watch.prev"), 92f, () => ctx.CycleWatch?.Invoke(-1)));
			actions.Add(new OnlineUiMemberAction(
				$"member.watch.next.{steamId:X}", ctx.T("member.watch.next"), 91f, () => ctx.CycleWatch?.Invoke(1)));
			if (ctx.CanFreeFly)
			{
				actions.Add(new OnlineUiMemberAction(
					$"member.freefly.{steamId:X}",
					ctx.T(ctx.IsFreeFly ? "member.freefly.off" : "member.freefly.on"),
					89f,
					() => ctx.ToggleFreeFly?.Invoke()));
			}
			actions.Add(new OnlineUiMemberAction($"member.watch.stop.{steamId:X}", ctx.T("member.watch.stop"), 90f, () => ctx.StopWatching?.Invoke()));
		}
		else if (row.CanSpectate)
		{
			actions.Add(new OnlineUiMemberAction(
				$"member.watch.{steamId:X}",
				ctx.T("member.watch"),
				70f,
				() =>
				{
					// The camera checks one thing this card cannot (whether that member's body exists on THIS
					// client), so a refusal is possible and has to be said rather than swallowed.
					if (ctx.WatchMember?.Invoke(steamId) == false)
					{
						ctx.Notify?.Invoke(ctx.T("member.watch.refused"));
					}
				}));
		}

		if (row.CanCarry)
		{
			actions.Add(new OnlineUiMemberAction($"member.carry.{steamId:X}", ctx.T("member.carry"), 70f, () => ctx.CarryRemote?.Invoke(steamId)));
		}

		if (row.CanPiggyback)
		{
			actions.Add(new OnlineUiMemberAction($"member.piggyback.{steamId:X}", ctx.T("member.piggyback"), 125f, () => ctx.PiggybackRemote?.Invoke(steamId), ctx.T("member.piggyback_help")));
		}

		if (row.CanCarryOnBack)
		{
			actions.Add(new OnlineUiMemberAction($"member.carry_on_back.{steamId:X}", ctx.T("member.carry_on_back"), 120f, () => ctx.CarryOnBackRemote?.Invoke(steamId), ctx.T("member.carry_back_help")));
		}

		if (row.CanDrop)
		{
			actions.Add(new OnlineUiMemberAction($"member.drop.{steamId:X}", ctx.T("member.drop"), 70f, () => ctx.DropCarried?.Invoke(steamId)));
		}

		if (row.CanRequestDrop)
		{
			actions.Add(new OnlineUiMemberAction($"member.get_down.{steamId:X}", ctx.T("member.get_down"), 90f, () => ctx.DropCarried?.Invoke(steamId)));
		}

		if (row.CanRequestDropFromCarrier)
		{
			actions.Add(new OnlineUiMemberAction(
				$"member.get_down_carrier.{steamId:X}",
				ctx.T("member.get_down"),
				90f,
				() => ctx.DropCarried?.Invoke(ctx.Session.LocalSteamId)));
		}

		if (row.CanPush)
		{
			actions.Add(new OnlineUiMemberAction($"member.push.{steamId:X}", ctx.T("member.push"), 70f, () => ctx.PushRemote?.Invoke(steamId)));
		}

		if (row.CanRecruit)
		{
			actions.Add(new OnlineUiMemberAction($"member.recruit.{steamId:X}", ctx.T("member.recruit"), 152f, () => ctx.RecruitPlayer?.Invoke(steamId), ctx.T("member.recruit_help")));
		}

		if (row.CanViewMedical)
		{
			actions.Add(new OnlineUiMemberAction(
				$"member.open_medical.{steamId:X}",
				ctx.T("member.open_medical"),
				80f,
				() => ctx.OpenRemoteMedical?.Invoke(steamId, ctx.DisplayName(steamId))));
		}

		if (row.CanTake)
		{
			foreach (var item in row.TakeableItems)
			{
				actions.Add(new OnlineUiMemberAction(
					$"member.take.{steamId:X}.{item.InstanceId:X}",
					ctx.F("member.take", item.ItemId, item.SlotIndex),
					ItemButtonWidth,
					() => ctx.TakeItem?.Invoke(steamId, item.InstanceId)));
			}
		}

		if (row.CanOpenBackpack && ctx.OpenRemoteBackpack is { } open)
		{
			actions.Add(new OnlineUiMemberAction(
				$"member.open_backpack.{steamId:X}",
				ctx.T("member.open_backpack"),
				BackpackButtonWidth,
				() => open(steamId, ctx.DisplayName(steamId))));
		}

		return actions;
	}

	/// <summary>The cooperative action card as display-list rows for the game's own controls. It is used by the quick
	/// panel for its selected target; host administration stays on the Admin page and the Players page uses
	/// <see cref="BuildRoster"/> instead so it remains information-only.</summary>
	internal static void Build(OnlineUiContext ctx, OnlineUiPageBuilder page, IReadOnlyList<OnlineUiMemberRow> rows)
	{
		if (rows.Count == 0)
		{
			page.Muted(ctx.T("member.no_members"));
			return;
		}

		foreach (var row in rows)
		{
			page.Label(Identity(ctx, row));
			page.Muted(Status(ctx, row));

			var interactions = InteractionActions(ctx, row);
			if (interactions.Count > 0)
			{
				var elements = new List<OnlineUiElementModel>(interactions.Count);
				foreach (var action in interactions)
				{
					elements.Add(page.ButtonElement(action.Id, action.Label, action.Invoke, action.Width, hoverText: action.HoverText));
				}

				page.Row([.. elements]);
			}

			page.Space();
		}
	}

	internal static void BuildRoster(OnlineUiContext ctx, OnlineUiPageBuilder page, IReadOnlyList<OnlineUiMemberRow> rows)
	{
		if (rows.Count == 0)
		{
			page.Muted(ctx.T("member.no_members"));
			return;
		}

		foreach (var row in rows)
		{
			page.Label(Identity(ctx, row));
			page.Muted(RosterStatus(ctx, row));
		}
	}
}
