namespace CasualtiesUnknownOnline;

/// <summary>
/// Read-only roster. Gameplay actions stay in the world interaction context;
/// host moderation belongs to the Admin page.
/// </summary>
internal static class OnlineUiPlayersDrawer
{
	internal static void Build(OnlineUiContext ctx, OnlineUiPageBuilder page)
	{
		var steam = ctx.Steam;
		if (!ctx.IpDirectActive && steam.CurrentLobbyId == 0)
		{
			page.Muted(ctx.T("players.not_in_session"));
			return;
		}

		page.Section(ctx.T("players.section"));
		OnlineUiMemberListDrawer.BuildRoster(ctx, page, OnlineUiMemberListDrawer.BuildRosterRows(ctx));
	}
}
