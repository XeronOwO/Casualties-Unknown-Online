using System;
using System.IO;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.OnlineUi;

/// <summary>Prevents the general Players page from regaining gameplay controls.</summary>
public sealed class OnlineUiPlayersPagePinTests
{
	[Fact]
	public void PlayersPageUsesTheReadOnlyRosterBuilder()
	{
		var source = PluginSource("OnlineUiPlayersDrawer.cs");

		Assert.Contains("OnlineUiMemberListDrawer.BuildRoster(ctx, page, OnlineUiMemberListDrawer.BuildRosterRows(ctx));", source, StringComparison.Ordinal);
		Assert.DoesNotContain("OnlineUiMemberListDrawer.Build(ctx", source, StringComparison.Ordinal);
	}

	[Fact]
	public void GameplayStopsStayOnDedicatedContextualSurfaces()
	{
		var riding = PluginSource("OnlineUiRidingHudDrawer.cs");
		var sleep = PluginSource("OnlineUiSleepHudDrawer.cs");
		var context = PluginSource("OnlineUiPlayerContextMenu.cs");
		var quick = PluginSource("OnlineUiQuickPanel.cs");

		Assert.Contains("riding.get_down", riding, StringComparison.Ordinal);
		Assert.Contains("sleep.wake", sleep, StringComparison.Ordinal);
		Assert.Contains("BuildActions(ctx, row)", context, StringComparison.Ordinal);
		Assert.Contains("OnlineUiMemberListDrawer.Build(ctx, page, [targetRow]);", quick, StringComparison.Ordinal);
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
