using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Permissions;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// Command console family: the host-only admin commands (kick, ban/unban, role refusal).
/// Split from the former single class so xUnit v2 (serial inside a class)
/// does not serialize this whole surface in one collection.
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleHostAdminTests
{
	[Fact]
	public void TheHostCanReadDeathCountsForTheGroupWithoutGrantingOtherPlayersAccess()
	{
		var (host, guest) = CreateSession();
		SeedHostEntities(host, GuestId, 5f);
		var console = host.Services.GetRequiredService<ICommandControl>();
		var before = console.Lines.Count;
		Assert.True(console.TryExecute("/deaths @a"));
		var replies = console.Lines.Skip(before).ToArray();
		Assert.Contains(replies, line => line.Text.Contains("player-1001", StringComparison.Ordinal));
		Assert.Contains(replies, line => line.Text.Contains("player-2001", StringComparison.Ordinal));
		var member = guest.Services.GetRequiredService<ICommandControl>();
		Assert.True(member.TryExecute("/deaths @a"));
		Assert.Equal("console.answer.deaths.host_only", member.Lines[^1].Key);
		Assert.True(member.TryExecute("/deaths @s"));
		Assert.Equal("console.answer.deaths.self", member.Lines[^1].Key);
	}

	[Theory]
	[InlineData("kick")]
	[InlineData("ban")]
	[InlineData("op")]
	[InlineData("deop")]
	[InlineData("deaths")]
	public void AmbiguousNamesNeverPickTheFirstMember(string verb)
	{
		using var w = ItemSimWorld.Create();
		var console = w.Host.Services.GetRequiredService<ICommandControl>();
		var completion = w.Host.Services.GetRequiredService<ICommandCompletionSource>();
		foreach (var member in w.Host.Session.Members)
		{
			member.DisplayName = member.SteamId == w.G1.SteamId ? " Kim " : "kim";
		}

		var choices = completion.Suggest($"/{verb} ki");
		Assert.Equal(["2001", "3001"], choices.Select(s => s.Text).OrderBy(id => id));
		Assert.All(choices, s => Assert.Contains(s.Text, s.DisplayText));
		Assert.True(console.TryExecute($"/{verb} Kim"));
		Assert.Equal("console.chat.ambiguous", console.Lines[^1].Key);
		Assert.True(console.TryExecute($"/{verb} 2001 extra"));
		Assert.Equal("console.hint.usage", console.Lines[^1].Key);
		Assert.Empty(w.Host.Services.GetRequiredService<CheatPermissions>().Granted);
		Assert.Empty(w.Host.Services.GetRequiredService<IHostBanService>().BannedSteamIds);
		Assert.Equal(2, w.Host.Session.Members.Count());
	}

	[Fact]
	public void QuotedNamesAndNumericNamesRoundTripThroughCompletion()
	{
		using var w = ItemSimWorld.Create();
		var editor = w.Host.Services.GetRequiredService<ConsoleInputSession>();
		var permissions = w.Host.Services.GetRequiredService<CheatPermissions>();
		foreach (var member in w.Host.Session.Members)
		{
			member.DisplayName = member.SteamId == w.G1.SteamId ? "[Kim" : "2001";
		}

		editor.Open();
		editor.SetInput("  /o");
		Assert.True(editor.CycleCompletion());
		Assert.Equal("  /op", editor.Input);
		editor.InsertText(" [K");
		Assert.True(editor.CycleCompletion());
		Assert.Equal("  /op \"[Kim\"", editor.Input);
		Assert.True(editor.Submit());
		Assert.True(permissions.IsGranted(w.G1.SteamId));
		editor.SetInput("/op 2001");
		var choice = Assert.Single(editor.LiveSuggestions, s => s.Text == "\"2001\"");
		Assert.Contains("2001", choice.DisplayText);
		Assert.True(editor.AcceptSuggestion(choice));
		Assert.True(editor.Submit());
		Assert.True(permissions.IsGranted(w.G2.SteamId));
	}

	[Fact]
	public void HostOnlyCommand_IsRefusedForGuest()
	{
		var (_, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = guest.Services.GetRequiredService<ICommandControl>();

		Assert.False(console.TryExecute("/kick 1"));
		Assert.Contains(console.Lines, l => l.Kind == ConsoleLineKind.Error && l.Text.Contains("host-only"));
	}

	[Fact]
	public void HostKick_RemovesMember()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		host.Session.Members.Single(m => m.SteamId == GuestId).DisplayName = "River";

		Assert.True(console.TryExecute($"/kick {GuestId}"));
		Assert.DoesNotContain(host.Session.Members, m => m.SteamId == GuestId);
		Assert.Equal("player-1001: Kicked member River.", console.Lines[^1].Text);
	}

	[Fact]
	public void HostBan_And_Unban_RoundTrip()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		var hostBan = host.Services.GetRequiredService<IHostBanService>();

		Assert.True(console.TryExecute($"/ban {GuestId}"));
		Assert.True(hostBan.IsBanned(GuestId));
		Assert.Equal("player-1001: Banned member player-2001.", console.Lines[^1].Text);

		Assert.True(console.TryExecute($"/unban {GuestId}"));
		Assert.False(hostBan.IsBanned(GuestId));
		Assert.Contains(console.Lines, l => l.Text.Contains("Unbanned"));
	}

	[Fact]
	public void SharedSyntaxRefusesExtraArgumentsBeforeActingAndUnbanAcceptsTheSuggestedHexForm()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var bans = host.Services.GetRequiredService<IHostBanService>();
		Assert.True(console.TryExecute($"/kick {GuestId} extra"));
		Assert.Equal("console.hint.usage", console.Lines[^1].Key);
		Assert.Contains(host.Session.Members, member => member.SteamId == GuestId);
		Assert.True(console.TryExecute("/ban"));
		Assert.Equal("console.hint.usage", console.Lines[^1].Key);
		Assert.True(console.TryExecute($"/ban {GuestId}"));
		var hex = Assert.Single(completion.Suggest("/unban 0x")).Text;
		Assert.Equal($"0x{GuestId:X}", hex);
		Assert.True(console.TryExecute($"/unban {hex}"));
		Assert.False(bans.IsBanned(GuestId));
	}

	[Fact]
	public void Suggest_ReturnsMemberIdForKickArgument()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var suggestions = completion.Suggest($"/kick {GuestId}");

		Assert.Contains(suggestions, s => s.Text == GuestId.ToString());
	}
}
