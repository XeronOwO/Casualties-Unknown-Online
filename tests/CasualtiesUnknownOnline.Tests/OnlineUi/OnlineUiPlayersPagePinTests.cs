using System;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

/// <summary>Each person has one roster entry. World actions retain their native context.</summary>
public sealed class OnlineUiPlayersPagePinTests
{
	[Fact]
	public void TheWorldMenuOpensTheBackpackAndLeavesDismountToTheRideControl()
	{
		var actions = PluginSource("OnlineUiMemberListDrawer.cs");
		Assert.Contains("member.open_backpack.", actions, StringComparison.Ordinal);
		Assert.DoesNotContain("member.take.", actions, StringComparison.Ordinal);
		Assert.DoesNotContain("member.get_down", actions, StringComparison.Ordinal);
		Assert.Contains("member.drop.", actions, StringComparison.Ordinal);
		var hud = PluginSource("OnlineUiRidingHudDrawer.cs");
		Assert.Contains("riding.get_down", hud, StringComparison.Ordinal);
		Assert.Contains("BottomCenter(\"\", 0f,", hud, StringComparison.Ordinal);
	}

	[Fact]
	public void PlayersOwnsTheRosterAndBansWhileRulesHasNeither()
	{
		var players = PluginSource("OnlineUiPlayersDrawer.cs");
		var admin = PluginSource("OnlineUiAdminDrawer.cs");
		Assert.Contains("OnlineUiMemberListDrawer.BuildRows(ctx)", players, StringComparison.Ordinal);
		Assert.Contains("if (IsHost(ctx))", players, StringComparison.Ordinal);
		Assert.Contains("ctx.HostBan.BannedSteamIds", players, StringComparison.Ordinal);
		Assert.Contains("ctx.UnbanMember?.Invoke(steamId)", players, StringComparison.Ordinal);
		Assert.DoesNotContain("MemberListDrawer", admin, StringComparison.Ordinal);
		Assert.DoesNotContain("HostBan", admin, StringComparison.Ordinal);
		Assert.Contains("BuildRules(ctx, page, isHost)", admin, StringComparison.Ordinal);
	}

	[Fact]
	public void GameplayRequiresARenderedBodyAndLeavesLocationMarkersPassive()
	{
		var players = PluginSource("OnlineUiPlayersDrawer.cs");
		var menu = PluginSource("OnlineUiPlayerContextMenu.cs");
		Assert.DoesNotContain("InteractionActions", players, StringComparison.Ordinal);
		Assert.Contains("OnlineUiMemberListDrawer.InteractionActions(ctx, row)", menu, StringComparison.Ordinal);
		Assert.Contains("row is null || row.IsLocal || !row.InWorld", menu, StringComparison.Ordinal);
		Assert.Contains("page.Button(action.Id", menu, StringComparison.Ordinal);
		Assert.Contains("TryGetRemoteBodyBounds(", menu, StringComparison.Ordinal);
		Assert.DoesNotContain("MemberAtScreenPoint", menu, StringComparison.Ordinal);
		Assert.True(menu.IndexOf("IsWorldItemUnderPointer(", StringComparison.Ordinal) < menu.IndexOf("FindRemoteTargetsAt(", StringComparison.Ordinal));
		Assert.Contains("RemoteTargetPicker.Find(", menu, StringComparison.Ordinal);
		Assert.Contains("_hits.Count < 2 || !DrawOverlappingBodies(", menu, StringComparison.Ordinal);
		Assert.Contains("remaining.Length < 2", menu, StringComparison.Ordinal);
		Assert.Contains("selected: id == target, hoverText: fullName", menu, StringComparison.Ordinal);
		Assert.DoesNotContain("member.watch", PluginSource("OnlineUiMemberListDrawer.cs"), StringComparison.Ordinal);
		Assert.DoesNotContain("CycleWatch", PluginSource("OnlineUiSleepHudDrawer.cs"), StringComparison.Ordinal);
		Assert.DoesNotContain("InteractionPanelKey", PluginSource("PluginHost.cs"), StringComparison.Ordinal);
		Assert.DoesNotContain("QuickPanel", PluginSource("OnlineUiOverlay.cs"), StringComparison.Ordinal);
	}

	[Fact]
	public void WatchingHasItsOwnControlsWithoutAWorldOrSleepTarget()
	{
		var spectating = PluginSource("OnlineUiSpectatorHudDrawer.cs");
		Assert.Contains("ctx.CanWatch", spectating, StringComparison.Ordinal);
		Assert.Contains("ctx.CanFreeFly", spectating, StringComparison.Ordinal);
		Assert.Contains("ctx.CanCycleWatch", spectating, StringComparison.Ordinal);
		foreach (var action in new[] { "watch", "previous", "next", "free", "stop" })
		{
			Assert.Contains($"spectator.{action}", spectating, StringComparison.Ordinal);
		}
		Assert.Contains("OnlineUiSpectatorHudDrawer.Build(", PluginSource("OnlineUiOverlay.cs"), StringComparison.Ordinal);
		Assert.DoesNotContain("WatchMember", PluginSource("OnlineUiContext.cs"), StringComparison.Ordinal);
	}

	[Fact]
	public void GameplayStopsStayOnDedicatedContextualSurfaces()
	{
		Assert.Contains("riding.get_down", PluginSource("OnlineUiRidingHudDrawer.cs"), StringComparison.Ordinal);
		Assert.Contains("sleep.wake", PluginSource("OnlineUiSleepHudDrawer.cs"), StringComparison.Ordinal);
		Assert.Contains("DrawOverlappingBodies", PluginSource("OnlineUiPlayerContextMenu.cs"), StringComparison.Ordinal);
	}

	[Fact]
	public void SleepRosterStartsCompactAndKeepsItsDetailsPlayerControlled()
	{
		var overlay = PluginSource("OnlineUiOverlay.cs");
		var sleep = PluginSource("OnlineUiSleepHudDrawer.cs");

		Assert.Contains("OnlineUiSleepRosterDisclosure", overlay, StringComparison.Ordinal);
		Assert.Contains("sleep.roster.summary", sleep, StringComparison.Ordinal);
		Assert.Contains("sleep.roster.details", sleep, StringComparison.Ordinal);
		Assert.Contains("sleep.roster.collapse", sleep, StringComparison.Ordinal);
		Assert.Contains("disclosure.IsExpanded", sleep, StringComparison.Ordinal);
		Assert.DoesNotContain("sleep.roster.close", sleep, StringComparison.Ordinal);
		Assert.DoesNotContain("disclosure.Dismiss", sleep, StringComparison.Ordinal);
		Assert.Contains("disclosure.ObserveRoster(rosterState);", sleep, StringComparison.Ordinal);
		Assert.DoesNotContain("_sleepRosterDisclosure.Reset()", overlay, StringComparison.Ordinal);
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
}
