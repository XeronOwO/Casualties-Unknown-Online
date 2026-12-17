using System.Linq;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Localization;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Chat;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using static CasualtiesUnknownOnline.Tests.Session.CommandConsoleTestSession;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// Command console family: command dispatch, help and the plain-text chat echo.
/// Split from the former single class so xUnit v2 (serial inside a class)
/// does not serialize this whole surface in one collection.
/// </summary>
[Trait("Category", "Integration")]
public class CommandConsoleDispatchTests
{
	[Fact]
	public void PlayerListAndIdentityUseNamesOnBothSidesOfADirectSession()
	{
		const ulong peer = 70123456789012345;
		var (host, guest) = TestNode.CreatePair(1, peer, LobbyId);
		host.Steam.Personas[1] = "小满";
		guest.Steam.Personas[peer] = "Kim";
		((ISessionControl)host.Session).GetOrCreateMember(peer).DisplayName = "Kim";
		((ISessionControl)guest.Session).GetOrCreateMember(1).DisplayName = "小满";
		foreach (var node in new[] { host, guest })
		{
			var console = node.Services.GetRequiredService<ICommandControl>();
			Assert.True(console.TryExecute("/players"));
			var list = console.Lines[^1].Text;
			Assert.Contains("小满", list);
			Assert.Contains("Kim", list);
			Assert.DoesNotContain("1", list);
			Assert.True(console.TryExecute("/whoami"));
			var identity = console.Lines[^1].Text;
			Assert.Contains("小满", identity);
			Assert.DoesNotContain("1", identity);
		}
	}

	[Fact]
	public void MissingPlayerNamesUseTheReadersLanguageNotNetworkPlaceholders()
	{
		var session = new FakeSessionControl();
		session.AddMember(42, "player-2A");
		static string Chinese(string key) => LocalizationCatalog.Chinese[key];
		Assert.Equal(Chinese("common.role_host"), ConsolePlayerName.Capture(session, 1).Render(Chinese));
		Assert.Equal(Chinese("ui.unknown_player"), ConsolePlayerName.Capture(session, 42).Render(Chinese));
		Assert.Equal(Chinese("ui.unknown_player"), ConsolePlayerName.Capture(session, 43).Render(Chinese));
	}

	[Fact]
	public void LanguageChangesReachUsageHelpCompletionAndRefusalsWithoutReregistration()
	{
		var language = new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "en" });
		var (host, _) = CreateSession(services => services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(language)));
		var console = host.Services.GetRequiredService<ICommandControl>();
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var english = completion.Commands.Single(c => c.Name == "kick");
		language.Set(new() { Language = "zh" });
		var chinese = completion.Commands.Single(c => c.Name == "kick");
		Assert.Equal("/kick <SteamID|显示名>", chinese.Usage);
		Assert.Contains("踢出", chinese.Description);
		Assert.Equal(chinese.Description, Assert.Single(completion.Suggest("/kick")).Description);
		Assert.Equal(chinese.Usage, Assert.Single(completion.GetHint("/kick")!.Args));
		Assert.Equal("/help [命令名]", completion.GetHint("/? invalidverb")!.Args[1]);
		Assert.True(console.TryExecute("/? kick"));
		Assert.Contains(chinese.Description, console.Lines.Last().Text);
		Assert.Contains("用法：" + chinese.Usage, console.Lines.Last().Text);
		Assert.True(console.TryExecute("/kick"));
		Assert.Equal("用法：" + chinese.Usage, console.Lines.Last().Text);
		Assert.True(console.TryExecute("/list"));
		Assert.Contains($"本机：player-{HostId}（房主）", console.Lines.Last().Text);
		Assert.True(console.TryExecute("/whoami"));
		Assert.Contains("房主", console.Lines.Last().Text);
		language.Set(new() { Language = "en" });
		Assert.Equal(english.Usage, Assert.Single(completion.GetHint("/kick")!.Args));
		Assert.Equal(english.Description, Assert.Single(completion.Suggest("/kick")).Description);
	}

	[Fact]
	public void SupplyNotificationAndHistoryTranslateTheTermsWithoutChangingModIds()
	{
		var language = new MutableOptionsMonitor<LocalizationOptions>(new() { Language = "zh" });
		var (host, _) = CreateSession(services => services.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<LocalizationOptions>>(language)));
		var console = host.Services.GetRequiredService<ICommandControl>();
		var reader = host.Services.GetRequiredService<ILocalizationService>();
		host.Services.GetRequiredService<IStartingSupplyPublisher>().Publish(new StartingSupplyGrantReport(
			StartingSupplyGrantReport.Disposition.Granted, "full", ["lantern", "waterbottle"], ["trashbag", "mod:light"]));
		var line = console.Lines[^1];
		Assert.Equal("已发放完整补给（提灯、水瓶）。另有 2 件物品放不进背包，已落在脚下（垃圾袋、mod:light）。", line.Text);
		language.Set(new() { Language = "en" });
		var english = line.Render(reader.T(line.Key!), reader.T);
		Assert.Contains("(full)", english);
		Assert.Contains("lantern, waterbottle", english);
		Assert.Contains("trashbag, mod:light", english);
		language.Set(new() { Language = "zh" });
		Assert.Equal(line.Text, line.Render(reader.T(line.Key!), reader.T));
	}

	[Fact]
	public void MalformedTranslationsFallBackAndUserTextIsNeverFormattedTwice()
	{
		var line = new ConsoleLine(ConsoleLineKind.Info, "fallback", 1, Key: "mod.reply", Args: ["{item:1}"]);
		Assert.Equal("fallback", line.Render("mod.reply"));
		Assert.Equal("fallback", line.Render("{1}"));
		Assert.Equal("fallback", line.Render("{"));
		Assert.Equal("Result: {item:1}", line.Render("Result: {0}"));
	}

	[Fact]
	public void Help_ReturnsAvailableCommands()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/help"));
		Assert.Contains(console.Lines, l => l.Text.Contains("/help"));
		Assert.Contains(console.Lines, l => l.Text.Contains("/kick"));
	}

	[Fact]
	public void UnknownCommand_AddsErrorLine()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.False(console.TryExecute("/no-such-command"));
		Assert.Contains(console.Lines, l => l.Kind == ConsoleLineKind.Error && l.Text.Contains("Unknown command"));
	}

	[Fact]
	public void PlainText_SendsChatAndEchoesInConsole()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		var chat = host.Services.GetRequiredService<IChatControl>();

		Assert.True(console.TryExecute("hello from console"));
		Assert.Contains(chat.Recent, l => l.Text == "hello from console");
		Assert.Contains(console.Lines, l => l.Text == "You: hello from console");
	}

	[Fact]
	public void KeyedFeedbackRollsOutOfTheSameBoundedBufferAsPlainLines()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		console.Clear();
		Assert.True(console.TryExecute("/list"));
		for (var i = 0; i <= 200; i++)
		{
			Assert.False(console.TryExecute($"/missing{i}"));
		}

		Assert.Equal(200, console.Lines.Count);
		Assert.Equal("missing1", Assert.Single(console.Lines[0].Args!));
		Assert.True(console.TryExecute("/? list"));
		Assert.Contains("/players", console.Lines[199].Text);
	}

	[Fact]
	public void Clear_EmptiesOutput()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		console.TryExecute("/help");

		Assert.True(console.Lines.Count > 0);
		console.Clear();
		Assert.Empty(console.Lines);
	}

	[Fact]
	public void Suggest_ReturnsCommandNamesForPrefix()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var suggestions = completion.Suggest("/k");

		Assert.Contains(suggestions, s => s.Text == "kick");
	}

	[Fact]
	public void Suggest_IncludesDescriptionForCommand()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var suggestions = completion.Suggest("/k");

		Assert.Contains(suggestions, s => s.Text == "kick" && s.Hint == CommandSuggestionHint.Command && s.Args.Length == 1 && Equals(s.Args[0], "kick"));
	}

	[Fact]
	public void Help_WithCommandName_ShowsUsage()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/help kick"));
		Assert.Contains(console.Lines, l => l.Text.Contains("Usage: /kick"));
	}

	[Fact]
	public void GetHint_ReturnsUsageForKnownCommand()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var hint = completion.GetHint("/kick");

		Assert.Equal("console.hint.usage", hint!.Key);
		Assert.Contains("/kick <steamId|displayName>", hint.Args[0] as string);
	}
}
