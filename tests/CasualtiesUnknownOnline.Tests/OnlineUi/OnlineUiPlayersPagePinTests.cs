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
		var memberList = PluginSource("OnlineUiMemberListDrawer.cs");

		Assert.Contains("OnlineUiMemberListDrawer.BuildRoster(ctx, page, OnlineUiMemberListDrawer.BuildRosterRows(ctx));", source, StringComparison.Ordinal);
		Assert.DoesNotContain("OnlineUiMemberListDrawer.Build(ctx", source, StringComparison.Ordinal);

		var rosterBody = MethodBody(memberList, "internal static void BuildRoster(");
		Assert.Contains("page.Label(", rosterBody, StringComparison.Ordinal);
		Assert.Contains("page.Muted(", rosterBody, StringComparison.Ordinal);
		Assert.DoesNotContain("page.Button(", rosterBody, StringComparison.Ordinal);
		Assert.DoesNotContain("page.ButtonElement(", rosterBody, StringComparison.Ordinal);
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
