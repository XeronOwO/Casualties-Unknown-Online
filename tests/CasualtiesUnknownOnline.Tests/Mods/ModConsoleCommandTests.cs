using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

/// <summary>
/// The local mod console-command surface: registration through
/// <see cref="IModConsoleCommands"/> feeds the same in-game command console as
/// built-ins, commands execute only on the local process, metadata is visible
/// to completion/help, host-only is enforced by role, permissionless mods are
/// refused, duplicate/foreign unregister attempts are safe.
/// </summary>
[Trait("Category", "Integration")]
public class ModConsoleCommandTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static TestCommandMod CommandMod(TestNode node) =>
		(TestCommandMod)node.Services.GetRequiredService<ModService>().LoadedMods.Single(m => m is TestCommandMod);

	private static TestPermissionlessCommandMod PermissionlessMod(TestNode node) =>
		(TestPermissionlessCommandMod)node.Services.GetRequiredService<ModService>()
			.LoadedMods.Single(m => m is TestPermissionlessCommandMod);

	[Fact]
	public void ModConsoleCommand_ExecutesLocallyAndAppearsInCompletion()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.Contains(completion.Suggest("/cpi"), s => s.Text == "cping");

		Assert.True(console.TryExecute("/cping hello world"));

		Assert.Contains(console.Lines, l => l.Text == "player-1001: console:hello world");
		Assert.Contains(mod.ConsoleExecutions, e => e.Name == "cping"
			&& e.Arguments.SequenceEqual(["hello world"])
			&& e.LocalSteamId == HostId);
	}

	[Fact]
	public void ModConsoleCommand_Refusal_RendersAsAnErrorLine()
	{
		// The contract's point, from a mod's side: a handler that answers ConsoleAnswer.Refused prints with the
		// console's error kind, so a refusal can never wear the success colour.
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/crefuse"));

		Assert.Contains(console.Lines,
			l => l.Kind == ConsoleLineKind.Error && l.Text == "refused by the test mod");
	}

	[Fact]
	public void ModConsoleCommand_MetadataIsAvailableToConsoleSurface()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var spec = completion.Commands.Single(c => c.Name == "cping");

		Assert.Equal("Local console echo", spec.Description);
		Assert.Equal("/cping <text>", spec.Usage);
		Assert.Equal(CommandPermission.Anyone, spec.Permission);
		Assert.Contains(CommandArgumentKind.Text, spec.ArgumentKinds);
	}

	[Fact]
	public void ModMetadataUsesTheCanonicalNameAndExplicitDescriptionKeyEvenForAliases()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var context = CommandMod(host).Context!;
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var console = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(context.Localisation.RegisterCatalog("en", """
			{
			  "test.commands.custom": "Explicit description",
			  "test.commands.cmd.myverb.desc": "Ignored description",
			  "test.commands.cmd.myverb.usage": "/myverb <translated>",
			  "test.commands.cmd.cping.desc": "Translated echo"
			}
			"""));
		Assert.True(context.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"myverb", "Fallback", _ => ConsoleAnswer.Silent, aliases: ["myalias"], descriptionKey: "test.commands.custom")));
		Assert.Equal("Explicit description", Assert.Single(completion.Suggest("/myalias")).Description);
		Assert.Equal("/myverb <translated>", Assert.Single(completion.GetHint("/myalias")!.Args));
		Assert.True(console.TryExecute("/help myalias"));
		Assert.Contains("Explicit description", console.Lines.Last().Text);
		Assert.Contains("/myverb <translated>", console.Lines.Last().Text);
		var echo = completion.Commands.Single(c => c.Name == "cping");
		Assert.Equal("Translated echo", echo.Description);
		Assert.Equal("/cping <text>", echo.Usage);
	}

	[Fact]
	public void ModConsoleCommand_PrefixesRefreshCompletionAndFinalValuesStillCycle()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completer = new DelegateCompleter(context => context.Partial switch
		{
			"" => [new CommandCompletion("{", "test.commands.open", [1], verbatim: true) { ResetCycle = true }],
			"{" => [new CommandCompletion("{Mode:", verbatim: true) { ResetCycle = true }],
			"{Mode:" => [new CommandCompletion("{Mode:calm}"), new CommandCompletion("{Mode:rough}")],
			_ => [],
		});
		Assert.True(CommandMod(host).Context!.ConsoleCommands.Register(new ConsoleCommandDefinition(
			"cstate", "Complete a state", _ => ConsoleAnswer.Silent,
			syntax: [new(CommandArgument.Value("state", completer: completer, hintKey: "test.commands.state"))])));
		var session = new ConsoleInputSession(
			host.Services.GetRequiredService<ICommandControl>(), host.Services.GetRequiredService<ICommandCompletionSource>());
		session.Open();
		session.SetInput("/cstate ");

		var first = Assert.Single(session.DisplaySuggestions);
		Assert.Equal(CommandSuggestionHint.KeyedText, first.Hint);
		Assert.Collection(first.Args, key => Assert.Equal("test.commands.open", key), arg => Assert.Equal(1, arg));
		Assert.True(session.CycleCompletion());
		Assert.Equal("/cstate {", session.Input);
		Assert.Equal("test.commands.state", Assert.Single(Assert.Single(session.DisplaySuggestions).Args));
		Assert.True(session.CycleCompletion());
		Assert.Equal("/cstate {Mode:", session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/cstate {Mode:calm}", session.Input);
		Assert.True(session.CycleCompletion());
		Assert.Equal("/cstate {Mode:rough}", session.Input);
	}

	[Fact]
	public void ModConsoleCommand_ResourceLocationCompletion_ReturnsCatalog()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var suggestions = completion.Suggest("/cresource casualties_unknown:");

		Assert.Contains(suggestions, s => s.Text == "casualties_unknown:player");
	}

	[Fact]
	public void ModConsoleCommand_DeclaredKind_GetsTheFrameworkSource()
	{
		// Stage 2 of the console contract: a mod parameter that declares a framework KIND gets the same source a built-in parameter of that kind gets — the
		// selector offers the @ forms (with their filters) and the members who are actually reachable, without the mod writing a completer.
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var all = completion.Suggest("/cselect @a");
		var every = completion.Suggest("/cselect @");

		Assert.Contains(all, s => s.Text == "@a" && s.Hint == CommandSuggestionHint.SelectorAllPlayers);
		Assert.Contains(every, s => s.Text == "@a");
		Assert.Contains(every, s => s.Text == "@p");
	}

	[Fact]
	public void ModConsoleCommand_ResourceLocationCompletion_InsertsCanonicalModId()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();

		var suggestions = completion.Suggest("/cresource wooden");

		Assert.Contains(suggestions, s => s.Text == "testcontent:wooden.sword");
		Assert.DoesNotContain(suggestions, s => s.Text == "wooden.sword");
	}

	[Fact]
	public void ModConsoleCommand_ResourceLocation_ExecutesLocally()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(console.TryExecute("/cresource casualties_unknown:player"));

		Assert.Contains(console.Lines, l => l.Text == "player-1001: resource:casualties_unknown:player");
		Assert.Contains(mod.ConsoleExecutions, e => e.Name == "cresource" && e.LocalSteamId == HostId);
	}

	[Fact]
	public void ModConsoleCommand_HostOnly_IsRefusedForGuest()
	{
		var (_, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = guest.Services.GetRequiredService<ICommandControl>();

		Assert.False(console.TryExecute("/chost"));
		Assert.Contains(console.Lines, l => l.Kind == ConsoleLineKind.Error && l.Text.Contains("host-only"));
	}

	[Fact]
	public void PermissionlessMod_CannotRegisterConsoleCommands()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = PermissionlessMod(host);

		Assert.False(mod.ConsoleOrdinaryRegistration);
		Assert.False(mod.ConsoleHostRegistration);
		Assert.False(mod.Context!.ConsoleCommands.IsRegistered("cordinary"));
		Assert.DoesNotContain(host.Services.GetRequiredService<ICommandCompletionSource>().Commands,
			c => c.Name == "cordinary");
	}

	[Fact]
	public void FailedBind_WithdrawsLocalAndRelayedCommandsAndReleasesAllNames()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var console = host.Services.GetRequiredService<ICommandControl>();
		var registry = host.Services.GetRequiredService<ConsoleCommandRegistry>();
		Assert.DoesNotContain(registry.All, command => command.OwnerModId == TestBindFailingMod.Id);
		Assert.False(console.TryExecute("/" + TestBindFailingMod.LocalCommand));
		Assert.False(console.TryExecute("/" + TestBindFailingMod.RelayAlias));

		var guestConsole = guest.Services.GetRequiredService<ICommandControl>();
		var relay = guest.Services.GetRequiredService<CommandRelayHub>();
		Assert.True(relay.Submit(new(TestBindFailingMod.Id, TestBindFailingMod.RelayCommand, TestBindFailingMod.RelayAlias), []));
		Assert.Equal("console.command.relay_not_hosted", guestConsole.Lines[^1].Key);

		var commands = CommandMod(host).Context!.ConsoleCommands;
		Assert.True(commands.Register(new ConsoleCommandDefinition(TestBindFailingMod.RelayCommand, "Replacement",
			_ => ConsoleAnswer.Ok("reclaimed"), aliases: [TestBindFailingMod.RelayAlias, TestBindFailingMod.LocalCommand])));
		Assert.True(console.TryExecute("/" + TestBindFailingMod.RelayAlias));
		Assert.Equal("player-1001: reclaimed", console.Lines[^1].Text);
	}

	[Fact]
	public void RepeatedAliasIsRefusedBeforeItClaimsAnyRegistrySlot()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var commands = CommandMod(host).Context!.ConsoleCommands;
		var invalid = new ConsoleCommandDefinition("calias", "Alias", _ => ConsoleAnswer.Silent, aliases: ["dup", "dup"]);
		Assert.False(commands.Register(invalid));
		Assert.True(commands.Register(new ConsoleCommandDefinition("calias", "Alias", _ => ConsoleAnswer.Silent, aliases: ["dup"])));
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		Assert.Contains(completion.Suggest("/help du"), s => s.Text == "dup" && Equals(s.Args[0], "calias"));
	}

	[Fact]
	public void DuplicateConsoleCommand_IsRefused()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);

		var duplicate = new ConsoleCommandDefinition(
			"cping", "Duplicate", _ => ConsoleAnswer.Ok("duplicate"), usage: "/cping");

		Assert.False(mod.Context!.ConsoleCommands.Register(duplicate));
		Assert.True(mod.Context.ConsoleCommands.IsRegistered("cping"));
		Assert.Contains(host.Services.GetRequiredService<ICommandCompletionSource>().Commands,
			c => c.Name == "cping" && c.Description == "Local console echo");
	}

	[Fact]
	public void Unregister_RemovesOwnConsoleCommand()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);
		var completion = host.Services.GetRequiredService<ICommandCompletionSource>();
		var console = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(mod.Context!.ConsoleCommands.Unregister("cping"));
		Assert.False(mod.Context.ConsoleCommands.IsRegistered("cping"));
		Assert.False(console.TryExecute("/cping x"));
		Assert.DoesNotContain(completion.Commands, c => c.Name == "cping");
	}

	[Fact]
	public void Unregister_ForeignOrUnknownName_IsRefused()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);

		Assert.False(mod.Context!.ConsoleCommands.Unregister("not-registered"));
		Assert.False(mod.Context.ConsoleCommands.Unregister("help"));
	}
}
