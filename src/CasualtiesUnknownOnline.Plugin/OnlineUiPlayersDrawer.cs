using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline;

/// <summary>One roster for people, with the session's rules kept on their own page.</summary>
internal static class OnlineUiPlayersDrawer
{
	internal static void Build(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		if (!ctx.IpDirectActive && ctx.Steam.CurrentLobbyId == 0)
		{
			page.Muted(ctx.T("players.not_in_session"));
			return;
		}

		page.Section(ctx.T("players.section"));
		if (ctx.Session.SessionActive)
		{
			page.Muted(ctx.F("voice.hint", ctx.TalkKey));
		}
		BuildMembers(ctx, page);
		if (IsHost(ctx))
		{
			BuildBans(ctx, page);
		}
	}

	private static bool IsHost(OnlineUiContext ctx) => ctx.Session.Role == SessionRole.Host && ctx.Session.SessionActive;

	private static void BuildMembers(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		var rows = OnlineUiMemberListDrawer.BuildRows(ctx);
		if (rows.Count == 0)
		{
			page.Muted(ctx.T("member.no_members"));
		}

		foreach (var row in rows)
		{
			page.Label(OnlineUiMemberListDrawer.Identity(ctx, row));
			page.Muted(row.CanSee && !row.IsLocal
				? OnlineUiMemberListDrawer.Status(ctx, row)
				: OnlineUiMemberListDrawer.RosterStatus(ctx, row));
			if (!row.IsLocal && ctx.Session.SessionActive)
			{
				var id = row.SteamId;
				var gain = ctx.Voice.Level(id);
				page.Slider($"member.voice.{id:X}", ctx.T("voice.volume"), gain, 0, 1,
					gain == 0 ? ctx.T("voice.muted") : $"{gain * 100:0}%", value => ctx.Voice.SetLevel(id, value));
			}
			if (IsHost(ctx))
			{
				if (!row.IsLocal && row.Handshaken)
				{
					page.Muted(OnlineUiMemberListDrawer.CheatStatus(ctx, row));
				}
				DrawActions(page, OnlineUiMemberListDrawer.AdminActions(ctx, row));
			}
			else if (row.IsLocal && ctx.Session.Role == SessionRole.Guest && ctx.Session.SessionActive)
			{
				page.Muted(OnlineUiMemberListDrawer.LocalCheatStatus(ctx, row.SteamId));
			}

			page.Space();
		}
	}

	private static void DrawActions(OnlineUiPageBuilder page, IReadOnlyList<OnlineUiMemberAction> actions)
	{
		if (actions.Count > 0)
		{
			page.Row(actions.Select(action => page.ButtonElement(action.Id, action.Label, action.Invoke,
				action.Width, hoverText: action.HoverText)).ToArray());
		}
	}

	private static void BuildBans(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		var bans = ctx.HostBan.BannedSteamIds;
		if (bans.Count == 0)
		{
			return;
		}

		page.Section(ctx.T("admin.ban_list"));
		foreach (var steamId in bans)
		{
			var name = ctx.HostBan.NameAtBan(steamId) ?? ctx.DisplayName(steamId);
			var label = name == $"player-{steamId:X}" ? name : $"[{steamId:X}] {name}";
			page.Row(
				page.LabelElement(label),
				page.ButtonElement($"member.unban.{steamId:X}", ctx.T("admin.unban"), () => ctx.UnbanMember?.Invoke(steamId), width: 104f));
		}
	}
}
