using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

[Trait("Category", "Integration")]
public class ModCommandSyntaxTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static IModConsoleCommands Commands(TestNode node) =>
		node.Services.GetRequiredService<ModService>().LoadedMods.OfType<TestCommandMod>().Single().Context!.ConsoleCommands;

	private static IModConsoleCommands ReaderCommands(TestNode node) =>
		node.Services.GetRequiredService<ModService>().LoadedMods.OfType<TestReadGameStateMod>().Single().Context!.ConsoleCommands;

	[Theory]
	[InlineData("music")]
	[InlineData("log")]
	public void ModSlashCommandsDoNotRemoveNativeUtilitiesOrLetCustomAliasesOverrideThem(string name)
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var console = host.Services.GetRequiredService<ICommandControl>();
		var native = new NativeConsoleInput();
		native.Bind(console);
		Assert.True(Commands(host).Register(new ConsoleCommandDefinition(name, "local mod", _ => ConsoleAnswer.Ok("mod reply"))));
		Assert.True(native.ShouldRunNativeLocalCommand(name, false));
		Assert.False(native.ShouldRunNativeLocalCommand(name, true));
		Assert.True(console.TryExecute("/" + name));
		Assert.Equal("player-1001: mod reply", console.Lines[^1].Text);
	}

	[Theory]
	[InlineData(CommandScope.Local)]
	[InlineData(CommandScope.HostRelayed)]
	public void FrameworkAttributesOnlySuccessfulRepliesWithoutAnyCommandSpecificFormatting(CommandScope scope)
	{
		var (host, guest) = CommandConsoleTestSession.CreateSession();
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var definition = new ConsoleCommandDefinition("canswer", "Reply", invocation => invocation.Arguments[0] switch
		{
			"plain" => ConsoleAnswer.Ok("raw {1}"),
			"unknown" => ConsoleAnswer.Ok("fallback", "test.missing"),
			"parts" => ConsoleAnswer.Ok("fallback", [new ConsoleAnswerPart("players.answer.no_rtt"), new ConsoleAnswerPart("console.history.empty")]),
			"refuse" => ConsoleAnswer.Refused("unchanged"),
			_ => ConsoleAnswer.Silent,
		}, scope: scope, syntax: [new(CommandArgument.Value("mode"))]);
		Assert.True(Commands(host).Register(definition));
		Assert.True(Commands(guest).Register(definition));
		Assert.True(console.TryExecute("/canswer plain"));
		Assert.Equal("player-2001: raw {1}", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/canswer unknown"));
		Assert.Equal("player-2001: fallback", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/canswer parts"));
		foreach (var line in console.Lines.TakeLast(2))
		{
			string Chinese(string key) => Runtime.Localization.LocalizationCatalog.Chinese[key];
			Assert.Equal("player-2001：" + Chinese(line.Key!), line.Render(Chinese(line.Key!), Chinese));
			Assert.Equal(line.Text, line.Render("{100}"));
		}

		Assert.True(console.TryExecute("/canswer refuse"));
		Assert.Equal("unchanged", console.Lines[^1].Text);
		var count = console.Lines.Count;
		Assert.True(console.TryExecute("/canswer silent"));
		Assert.Equal(count, console.Lines.Count);
	}

	[Fact]
	public void RelayedSelectorsUseTheRequestersBodyAtInvocationAndNeverFallBackToTheHost()
	{
		var (host, guest) = CommandConsoleTestSession.CreateSession();
		CommandConsoleTestSession.SeedHostEntities(host, GuestId, 8);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var calls = new List<ICommandInvocation>();
		var definition = new ConsoleCommandDefinition("cwho", "Read selector", invocation =>
		{
			calls.Add(invocation);
			return ConsoleAnswer.Silent;
		}, scope: CommandScope.HostRelayed, syntax: [new(CommandArgument.Value("who", CommandArgumentKind.Selector))]);
		Assert.True(ReaderCommands(host).Register(definition));
		Assert.True(ReaderCommands(guest).Register(definition));
		Assert.True(console.TryExecute("/cwho @s"));
		var call = Assert.Single(calls);
		Assert.Equal(HostId, call.LocalSteamId);
		Assert.Equal(GuestId, call.RequesterSteamId);
		Assert.Equal([GuestId], call.ResolvePlayers(call.Arguments[0]));
		Assert.Equal([GuestId], call.ResolvePlayers("@a[distance=..1]"));
		Assert.Equal([HostId], call.ResolvePlayers("@p[distance=5..10]"));
		Assert.Equal([GuestId, HostId], call.ResolvePlayers("@a[sort=nearest]"));
		Assert.Empty(call.ResolvePlayers("@a[distance=NaN]"));

		host.Session.Members.Single(member => member.SteamId == GuestId).InWorld = false;
		Assert.True(console.TryExecute("/cwho @a"));
		Assert.Equal(2, calls.Count);
		Assert.Empty(calls[1].ResolvePlayers("@a"));
		Assert.Empty(calls[1].ResolvePlayers("@s"));
		Assert.Equal([GuestId], call.ResolvePlayers("@s"));
	}

	[Theory]
	[InlineData(false, "@a")]
	[InlineData(true, "@a")]
	[InlineData(false, "1001")]
	[InlineData(true, "1001")]
	[InlineData(false, "Blue Moon")]
	[InlineData(true, "Blue Moon")]
	public void TypedSelectorKeepsItsLiteralOnLocalAndRelayedAlternatives(bool relay, string nickname)
	{
		var (host, guest) = CommandConsoleTestSession.CreateSession();
		CommandConsoleTestSession.SeedHostEntities(host, GuestId, 8);
		host.Session.Members.Single(member => member.SteamId == GuestId).DisplayName = nickname;
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = (relay ? guest : host).Services.GetRequiredService<ICommandControl>();
		var calls = new List<ICommandInvocation>();
		var definition = new ConsoleCommandDefinition("cpick", "Pick a player", call =>
		{
			calls.Add(call);
			return ConsoleAnswer.Silent;
		}, scope: relay ? CommandScope.HostRelayed : CommandScope.Local, syntax:
		[
			new(CommandArgument.Literal("text"), CommandArgument.Value("text")),
			new(CommandArgument.Literal("who"), CommandArgument.Value("who", CommandArgumentKind.Selector)),
		]);
		Assert.True(ReaderCommands(host).Register(definition));
		Assert.True(ReaderCommands(guest).Register(definition));
		Assert.True(console.TryExecute($"/cpick who \"{nickname}\""));
		var call = Assert.Single(calls);
		Assert.Equal([GuestId], call.ResolvePlayers(call.Arguments[1]));
		Assert.True(console.TryExecute($"/cpick text \"{nickname}\""));
		Assert.Equal(nickname, calls[1].Arguments[1]);
	}

	[Fact]
	public void LocalSelectorUsesTheLocalPlayerAndRequiresReadPermission()
	{
		var (host, _) = CommandConsoleTestSession.CreateSession();
		var console = host.Services.GetRequiredService<ICommandControl>();
		var calls = new List<IReadOnlyList<ulong>>();
		ConsoleCommandDefinition Define(string name) => new(name, "Read selector", invocation =>
		{
			calls.Add(invocation.ResolvePlayers(invocation.Arguments[0]));
			return ConsoleAnswer.Silent;
		}, syntax: [new(CommandArgument.Value("who", CommandArgumentKind.Selector))]);
		Assert.True(ReaderCommands(host).Register(Define("cread")));
		Assert.True(Commands(host).Register(Define("cnoread")));
		Assert.True(console.TryExecute("/cread @s"));
		Assert.True(console.TryExecute("/cnoread @s"));
		Assert.Equal(2, calls.Count);
		Assert.Equal([HostId], calls[0]);
		Assert.Empty(calls[1]);
	}

	[Fact]
	public void AlternativesMergeCommonPrefixesAndRejectTheSameInvalidWordsOnSubmit()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var console = host.Services.GetRequiredService<ICommandControl>();
		var invocations = new List<ICommandInvocation>();
		var set = CommandArgument.Literal("set");
		var command = new ConsoleCommandDefinition("csettings", "Set options", invocation =>
		{
			invocations.Add(invocation);
			return ConsoleAnswer.Silent;
		}, syntax:
		[
			new(set, CommandArgument.Literal("size"), CommandArgument.Choice("size", "small", "very large")),
			new(set, CommandArgument.Literal("color"), CommandArgument.Choice("color", "red", "blue")),
			new(CommandArgument.Literal("reset"), CommandArgument.Literal("all").Optional()),
		], aliases: ["cs"], usage: "/csettings set <key> <value> | reset [all]");
		Assert.True(Commands(host).Register(command));

		Assert.Equal(["set", "reset"], completion.Suggest("/cs ").Select(s => s.Text));
		Assert.Equal(["size", "color"], completion.Suggest("/cs SET ").Select(s => s.Text));
		Assert.Equal("blue", Assert.Single(completion.Suggest("/cs set color B")).Text);
		Assert.Empty(completion.Suggest("/cs set missing "));
		Assert.Empty(completion.Suggest("/cs reset all "));
		Assert.Equal("console.hint.usage", completion.GetHint("/cs set color bl")!.Key);
		Assert.Equal("missing", completion.GetHint("/cs set missing red")!.Args[0]);
		Assert.Equal("console.hint.no_match", completion.GetHint("/cs set color bl ")!.Key);
		foreach (var line in new[] { "/cs", "/cs set", "/cs set color small", "/cs reset extra", "/cs reset all extra" })
		{
			Assert.True(console.TryExecute(line));
			Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
			Assert.Equal("console.hint.usage", console.Lines[^1].Key);
			Assert.Contains(command.Usage, console.Lines[^1].Text);
		}

		Assert.Empty(invocations);
		var editor = host.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		editor.SetInput("/cs SET size ve");
		Assert.True(editor.CycleCompletion());
		Assert.Equal("/cs SET size \"very large\"", editor.Input);
		Assert.True(editor.Submit());
		Assert.Equal("cs", Assert.Single(invocations).Alias);
		Assert.Equal(["SET", "size", "very large"], invocations[0].Arguments);
		Assert.True(console.TryExecute("/csettings reset"));
		Assert.True(console.TryExecute("/csettings reset ALL"));
		Assert.Equal(3, invocations.Count);
	}

	[Fact]
	public void OpenValuesKeepTheirCompletionSourcesAndDoNotRejectAnUnlistedValue()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var console = host.Services.GetRequiredService<ICommandControl>();
		var option = CommandArgument.Value("option", completer: new DelegateCompleter(context =>
			context.Arguments.SequenceEqual(["color"]) && context.ParameterIndex == 1 && context.Partial == "r"
				? [new CommandCompletion("red")] : []), hintKey: "test.commands.color");
		Assert.True(Commands(host).Register(new ConsoleCommandDefinition("copen", "Open arguments",
			invocation => ConsoleAnswer.Ok(string.Join("|", invocation.Arguments)), syntax:
			[
				new(CommandArgument.Literal("color"), option),
				new(CommandArgument.Literal("select"), CommandArgument.Value("target", CommandArgumentKind.Selector)),
			])));

		var candidate = Assert.Single(completion.Suggest("/copen color r"));
		Assert.Equal("red", candidate.Text);
		Assert.Equal("test.commands.color", Assert.Single(candidate.Args));
		Assert.Contains(completion.Suggest("/copen select @"), suggestion => suggestion.Text == "@s");
		Assert.Equal("console.hint.usage", completion.GetHint("/copen color purple")!.Key);
		Assert.True(console.TryExecute("/copen color purple"));
		Assert.Equal("player-1001: color|purple", console.Lines[^1].Text);
		Assert.True(console.TryExecute("/cping one two"));
		Assert.Equal("player-1001: console:one two", console.Lines[^1].Text);
	}

	[Fact]
	public void InvalidDeclarationsNeverClaimTheNameOrAliasAndAnEmptyBranchRequiresZeroArguments()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var commands = Commands(host);
		var console = host.Services.GetRequiredService<ICommandControl>();
		var value = CommandArgument.Value("value");
		CommandSyntax[] malformed =
		[
			null!, new((CommandArgument)null!), new(CommandArgument.Value("")), new(CommandArgument.Choice("mode")),
			new(CommandArgument.Choice("mode", "ON", "on")), new(CommandArgument.Choice("mode", "on", "")),
			new(value.Optional(), value), new(CommandArgument.RemainingText("rest"), value),
		];
		foreach (var syntax in malformed)
		{
			Assert.False(commands.Register(new ConsoleCommandDefinition("cstrict", "Strict", _ => ConsoleAnswer.Silent,
				syntax: [syntax], aliases: ["cst"])));
		}

		Assert.True(commands.Register(new ConsoleCommandDefinition("cstrict", "Strict", _ => ConsoleAnswer.Ok("ran"), aliases: ["cst"])));
		Assert.True(console.TryExecute("/cst surplus"));
		Assert.Equal(ConsoleLineKind.Error, console.Lines[^1].Kind);
		Assert.True(console.TryExecute("/cst"));
		Assert.Equal("player-1001: ran", console.Lines[^1].Text);
	}

	[Fact]
	public void RelayPreservesRawTailAndHostRechecksTheBoundShapeWithoutReparsing()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var calls = new List<ICommandInvocation>();
		var definition = new ConsoleCommandDefinition("cnote", "Note", invocation =>
		{
			calls.Add(invocation);
			return ConsoleAnswer.Ok("stored");
		}, scope: CommandScope.HostRelayed,
			syntax: [new(CommandArgument.Literal("set"), CommandArgument.Value("name"), CommandArgument.RemainingText("text"))],
			usage: "/cnote set <name> <text>");
		Assert.True(Commands(host).Register(definition));
		Assert.True(Commands(guest).Register(definition));
		var editor = guest.Services.GetRequiredService<ConsoleInputSession>();
		editor.Open();
		const string body = "hello   \"abc\" \\path   ";
		editor.SetInput("/cnote set \"two words\"   " + body);
		Assert.True(editor.Submit());
		Assert.Equal("player-2001: stored", console.Lines[^1].Text);
		Assert.Equal(GuestId, Assert.Single(calls).RequesterSteamId);
		Assert.Equal(["set", "two words", body], calls[0].Arguments);

		Assert.True(console.TryExecute("/cnote set Bob"));
		Assert.Equal("console.hint.usage", console.Lines[^1].Key);
		Assert.True(console.TryExecute("/cnote set Bob " + new string('x', ModCommandPolicy.MaxArgumentLength + 1)));
		Assert.Equal("console.command.relay_arguments", console.Lines[^1].Key);
		var relay = host.Services.GetRequiredService<CommandRelayHub>();
		var route = new CommandRelayHub.Route("test.commands", "cnote");
		Assert.True(relay.AnswerOnHost(route, ["set", "Bob", "hello", "there"], GuestId, out var split));
		Assert.Equal(ConsoleAnswerKind.Refusal, split.Kind);
		Assert.True(relay.AnswerOnHost(route, ["unknown", "Bob", "hello"], GuestId, out var wrongWord));
		Assert.Equal(ConsoleAnswerKind.Refusal, wrongWord.Kind);
		Assert.Single(calls);
	}
}
