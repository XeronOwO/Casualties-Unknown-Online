using System;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

/// <summary>Pins the permission-management flow to the host's Admin surface and its replicated state.</summary>
public sealed class OnlineUiCheatPermissionFlowPinTests
{
	[Fact]
	public void AdminPageOwnsPermissionControlsAndShowsBothHostLocalLayers()
	{
		var admin = PluginSource("OnlineUiAdminDrawer.cs");
		var members = MethodBody(admin, "private static void BuildMembers(");
		var memberList = PluginSource("OnlineUiMemberListDrawer.cs");
		var status = MethodBody(memberList, "internal static string CheatStatus(");

		Assert.Contains("OnlineUiMemberListDrawer.AdminActions(ctx, row)", members, StringComparison.Ordinal);
		Assert.Contains("OnlineUiMemberListDrawer.CheatStatus(ctx, row)", members, StringComparison.Ordinal);
		Assert.Contains("if (IsHost(ctx))", members, StringComparison.Ordinal);
		Assert.Contains("(row.IsCheatGranted, row.IsCheatWhitelisted)", memberList, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.granted_whitelisted", status, StringComparison.Ordinal);
		Assert.Contains("AllowMemberCheatVerbs", status, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.switch_off", status, StringComparison.Ordinal);
	}

	[Fact]
	public void PlayersAndQuickPanelDoNotOfferHostAdministration()
	{
		var memberList = PluginSource("OnlineUiMemberListDrawer.cs");
		var build = MethodBody(memberList, "internal static void Build(");
		var roster = MethodBody(memberList, "internal static void BuildRoster(");

		Assert.DoesNotContain("AdminActions(ctx, row)", build, StringComparison.Ordinal);
		Assert.DoesNotContain("CheatStatus(ctx, row)", roster, StringComparison.Ordinal);
	}

	[Fact]
	public void LocalGuestReadsOnlyTheAnnouncedGrantAndSwitchWhileHostsAreOutsideTheRoster()
	{
		var members = MethodBody(PluginSource("OnlineUiAdminDrawer.cs"), "private static void BuildMembers(");
		var local = MethodBody(PluginSource("OnlineUiMemberListDrawer.cs"), "internal static string LocalCheatStatus(");

		Assert.Contains("!row.IsLocal && row.Handshaken", members, StringComparison.Ordinal);
		Assert.Contains("row.IsLocal && ctx.Session.Role == SessionRole.Guest", members, StringComparison.Ordinal);
		Assert.Contains("LocalCheatStatus(ctx, row.SteamId)", members, StringComparison.Ordinal);
		Assert.Contains("ctx.AnnouncedRules.Current?.AllowMemberCheatVerbs", local, StringComparison.Ordinal);
		Assert.Contains("ctx.AnnouncedCheats.GrantFor(peerId)", local, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.waiting", local, StringComparison.Ordinal);
		Assert.DoesNotContain("HostCheat", local, StringComparison.Ordinal);
		Assert.DoesNotContain("whitelist", local, StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public void VerifiedMemberPermissionControlsAreNotRestrictedToSteam()
	{
		var memberList = PluginSource("OnlineUiMemberListDrawer.cs");
		var actions = MethodBody(memberList, "internal static IReadOnlyList<OnlineUiMemberAction> AdminActions(");

		Assert.Contains("row.Handshaken", actions, StringComparison.Ordinal);
		Assert.Contains("ctx.HostCheat.CanManage(row.SteamId)", actions, StringComparison.Ordinal);
		Assert.DoesNotContain("!ctx.IpDirectActive", actions, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.grant", actions, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.revoke", actions, StringComparison.Ordinal);
		Assert.Contains("if (row.IsCheatWhitelisted)", actions, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.whitelist", actions, StringComparison.Ordinal);
	}

	[Fact]
	public void SuccessfulUiGrantAndRevokeAnnounceTheCurrentRoster()
	{
		var source = PluginSource("OnlineUiActions.cs");
		var grant = MethodBody(source, "public bool GrantCheatFromUi(");
		var revoke = MethodBody(source, "public bool RevokeCheatFromUi(");
		var memberList = PluginSource("OnlineUiMemberListDrawer.cs");
		var action = MethodBody(memberList, "private static void InvokeCheatPermissionAction(");

		Assert.Contains("_cheatAnnouncement.AnnounceAll()", grant, StringComparison.Ordinal);
		Assert.Contains("_hostCheat.IsGranted(targetSteamId)", grant, StringComparison.Ordinal);
		Assert.Contains("_cheatAnnouncement.AnnounceAll()", revoke, StringComparison.Ordinal);
		Assert.Contains("admin.cheat.change_failed", action, StringComparison.Ordinal);
	}

	private static string PluginSource(string fileName)
	{
		var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CasualtiesUnknownOnline.slnx")))
		{
			directory = directory.Parent;
		}

		if (directory is null)
		{
			throw new InvalidOperationException("could not locate repository root");
		}

		return File.ReadAllText(Path.Combine(directory.FullName, "src", "CasualtiesUnknownOnline.Plugin", fileName));
	}

	private static string MethodBody(string source, string signature)
	{
		var signatureStart = source.IndexOf(signature, StringComparison.Ordinal);
		Assert.True(signatureStart >= 0, $"could not find method signature {signature}");

		var bodyStart = source.IndexOf('{', signatureStart);
		Assert.True(bodyStart >= 0, $"could not find method body for {signature}");

		var depth = 0;
		for (var index = bodyStart; index < source.Length; index++)
		{
			if (source[index] == '{')
			{
				depth++;
			}
			else if (source[index] == '}' && --depth == 0)
			{
				return source[bodyStart..(index + 1)];
			}
		}

		throw new InvalidOperationException($"could not find closing brace for {signature}");
	}
}
