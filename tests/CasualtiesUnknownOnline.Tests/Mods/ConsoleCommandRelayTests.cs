using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

/// <summary>
/// Stage 3 of the console contract: a definition that declared <c>CommandScope.HostRelayed</c> runs on the HOST when a member types it, and the member prints the
/// host's answer in the member's own language. The tests use a real host/guest pair (the same transport the session runs), so "the guest never runs it" and "the
/// answer arrives keyed" are observed facts rather than claims.
/// </summary>
/// <remarks>
/// The host's console is resolved first on purpose: a relayed line is answered by the console's own command registry, and the session constructs that console
/// with its UI at startup. A host that never built one refuses the line with the "host does not run this" answer — pinned by the last test, because that is what a
/// half-started host really does and a silent drop is the failure worth catching.
/// </remarks>
[Trait("Category", "Integration")]
public class ConsoleCommandRelayTests
{
	private const ulong HostId = 76561198000000001;
	private const ulong GuestId = 76561198000000002;
	private const ulong LobbyId = 10977524123456789;

	[Fact]
	public void GuestRelayedCommand_RunsOnlyOnTheHost_AndAnswersTheGuest()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var hostMod = CommandMod(host);
		var guestMod = CommandMod(guest);
		_ = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(guest.Services.GetRequiredService<ICommandControl>().TryExecute("/crelay x"));

		// The host ran it, with the GUEST as the requester, and the guest never ran it locally.
		var execution = Assert.Single(hostMod.ConsoleExecutions, e => e.Name == "crelay");
		Assert.Equal(HostId, execution.LocalSteamId);
		Assert.Equal(HostId, execution.Session.LocalSteamId);
		Assert.Equal(GuestId, execution.RequesterSteamId);
		Assert.Null(execution.Alias);
		Assert.DoesNotContain(guestMod.ConsoleExecutions, e => e.Name == "crelay");

		// The answer reached the guest as a keyed line, so the guest's client renders the sentence in its own language.
		var line = guest.Services.GetRequiredService<ICommandControl>()
			.Lines
			.Last(l => l.Key == "test.commands.relay_answer");
		Assert.Equal(ConsoleLineKind.Success, line.Kind);
	}

	[Fact]
	public void HostRelayedCommand_OnTheHost_RunsInPlace()
	{
		// The host's own typed line is not relayed to itself: the same definition runs locally, with the host as the requester.
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var hostMod = CommandMod(host);
		_ = host.Services.GetRequiredService<ICommandControl>();

		Assert.True(host.Services.GetRequiredService<ICommandControl>().TryExecute("/crelay y"));

		var execution = Assert.Single(hostMod.ConsoleExecutions, e => e.Name == "crelay");
		Assert.Equal(HostId, execution.LocalSteamId);
		Assert.Equal(HostId, execution.RequesterSteamId);
	}

	[Fact]
	public void RelayedAliasPreservesTypedSpellingAndDoesNotCallTheSameNamedModApiCommand()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var hostMod = CommandMod(host);
		var guestMod = CommandMod(guest);
		_ = host.Services.GetRequiredService<ICommandControl>();
		foreach (var mod in new[] { hostMod, guestMod })
		{
			Assert.True(mod.Context!.ConsoleCommands.Register(new ConsoleCommandDefinition("echo", "Console echo", call =>
			{
				mod.ConsoleExecutions.Add(call);
				return ConsoleAnswer.Ok("from console");
			}, scope: CommandScope.HostRelayed, syntax: [new(CommandArgument.RemainingText("text"))], aliases: ["sayecho"])));
		}

		var console = guest.Services.GetRequiredService<ICommandControl>();
		Assert.True(console.TryExecute("/SayEcho hello   \"there\""));
		var call = Assert.Single(hostMod.ConsoleExecutions);
		Assert.Equal("echo", call.Name);
		Assert.Equal("SayEcho", call.Alias);
		Assert.Equal("hello   \"there\"", Assert.Single(call.Arguments));
		Assert.Equal("player-76561198000000002: from console", console.Lines[^1].Text);
		Assert.Empty(guestMod.ConsoleExecutions);
		Assert.Empty(hostMod.Executions);
		IModCommandResult? apiResult = null;
		Assert.True(guestMod.Context!.Commands.TryExecute("echo", ["api"], result => apiResult = result));
		Assert.Equal("api", apiResult?.Output);
		Assert.Single(hostMod.Executions);
		Assert.Single(hostMod.ConsoleExecutions);
	}

	[Theory]
	[InlineData("other.mod", "croute", null)]
	[InlineData("test.commands", "routealias", null)]
	[InlineData("test.commands", "croute", "cm")]
	[InlineData("test.commands", "croute", "croute")]
	[InlineData("test.commands", "cping", null)]
	public void HostRequiresTheOwnerCanonicalNameAndAliasToIdentifyOneRelayedCommand(string owner, string name, string? alias)
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var hostMod = CommandMod(host);
		_ = host.Services.GetRequiredService<ICommandControl>();
		Assert.True(hostMod.Context!.ConsoleCommands.Register(new ConsoleCommandDefinition("croute", "Route", invocation =>
		{
			hostMod.ConsoleExecutions.Add(invocation);
			return ConsoleAnswer.Ok("ran");
		}, scope: CommandScope.HostRelayed, aliases: ["routealias"])));
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var relay = guest.Services.GetRequiredService<CommandRelayHub>();
		Assert.True(relay.Submit(new(owner, name, alias), []));
		Assert.Equal("console.command.relay_not_hosted", console.Lines[^1].Key);
		Assert.Empty(hostMod.ConsoleExecutions);
	}

	[Fact]
	public void HostChecksPermissionAndIsolatesAThrowingHandler()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var hostMod = CommandMod(host);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var modCommands = hostMod.Context!.ConsoleCommands;
		Assert.True(modCommands.Register(new ConsoleCommandDefinition("cadmin", "Admin", _ => ConsoleAnswer.Ok("ran"),
			permission: CommandPermission.HostOnly, scope: CommandScope.HostRelayed, aliases: ["adminroute"])));
		Assert.True(modCommands.Register(new ConsoleCommandDefinition("cfail", "Fail", _ => throw new InvalidOperationException(),
			scope: CommandScope.HostRelayed)));
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var relay = guest.Services.GetRequiredService<CommandRelayHub>();
		Assert.True(relay.Submit(new("test.commands", "cadmin", "adminroute"), []));
		Assert.Equal("console.command.host_only", console.Lines[^1].Key);
		Assert.True(relay.Submit(new("test.commands", "cfail"), []));
		Assert.Equal("console.command.failed", console.Lines[^1].Key);
		Assert.True(console.TryExecute("/crelay next"));
		Assert.Equal("test.commands.relay_answer", console.Lines[^1].Key);
	}

	[Fact]
	public void OnlyTheMatchingHostReplySettlesTheConsoleRequestOnce()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var service = guest.Services.GetRequiredService<ModService>();
		var before = console.Lines.Count;
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = 20, Duplicate = true });
		ModCommandRequestMsg? request = null;
		host.Transport.MessageReceived += (_, frame) =>
		{
			if (frame[0] == (byte)NetMsg.ModCommandRequest)
			{
				request = NetPacket.DecodePayload<ModCommandRequestMsg>(frame);
			}
		};
		Assert.True(console.TryExecute("/crelay delayed"));
		Assert.NotNull(request);
		var result = new ModCommandResultMsg
		{
			RequestId = request.RequestId,
			ModId = "test.commands",
			Name = "crelay",
			Output = "not the answer",
			Success = true,
			SourceKind = CommandRelaySource.Console,
		};
		service.FireModCommandResultReceived(GuestId, result);
		result.ModId = "other.mod";
		service.FireModCommandResultReceived(HostId, result);
		result.ModId = "test.commands";
		result.Name = "ccheat";
		service.FireModCommandResultReceived(HostId, result);
		result.Name = "crelay";
		result.SourceKind = CommandRelaySource.ModApi;
		service.FireModCommandResultReceived(HostId, result);
		Assert.Equal(before, console.Lines.Count);
		network.Advance(20);
		Assert.Equal("test.commands.relay_answer", Assert.Single(console.Lines.Skip(before)).Key);
	}

	[Fact]
	public void FailedSendDoesNotReserveASlotAndTimeoutDiscardsLateReplies()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		network.SetFaults(GuestId, HostId, new LinkFaults { Down = true });
		Assert.True(console.TryExecute("/crelay unreachable"));
		Assert.Equal("console.command.relay_unavailable", console.Lines[^1].Key);
		network.ClearFaults(GuestId, HostId);
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = ModCommandPolicy.CommandRequestTimeoutMs + 1 });
		for (var i = 0; i <= ModCommandPolicy.MaxPendingRequests; i++)
		{
			Assert.True(console.TryExecute("/crelay delayed"));
		}

		// Only the first burst reaches the handler. Rate-limited requests and delayed replies both occupy a slot.
		Assert.Equal(ModRateLimitPolicy.CommandRequestBurst, CommandMod(host).ConsoleExecutions.Count);
		Assert.Equal(2, console.Lines.Count(line => line.Key == "console.command.relay_unavailable"));
		network.Advance(ModCommandPolicy.CommandRequestTimeoutMs);
		guest.Services.GetRequiredService<ModService>().Update();
		Assert.Equal(ModCommandPolicy.MaxPendingRequests, console.Lines.Count(line => line.Key == "console.command.relay_timeout"));
		network.Advance(1);
		Assert.DoesNotContain(console.Lines, line => line.Key == "test.commands.relay_answer");
		network.ClearFaults(HostId, GuestId);
		Assert.True(console.TryExecute("/crelay next"));
		Assert.Equal("test.commands.relay_answer", console.Lines[^1].Key);
	}

	[Theory]
	[InlineData(-1, true)]
	[InlineData(0, false)]
	[InlineData(1, false)]
	public void BothRegistriesCheckTheDeadlineWhenRepliesArriveBeforeUpdate(int offsetMs, bool onTime)
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		var before = console.Lines.Count;
		var results = new List<IModCommandResult>();
		var delay = ModCommandPolicy.CommandRequestTimeoutMs + offsetMs;
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = delay, Duplicate = true });
		Assert.True(console.TryExecute("/crelay delayed"));
		Assert.True(CommandMod(guest).Context!.Commands.TryExecute("echo", ["delayed"], results.Add));

		network.Advance(delay);
		var result = Assert.Single(results);
		Assert.Equal(onTime, result.Success);
		if (onTime)
		{
			Assert.Equal("delayed", result.Output);
		}
		else
		{
			Assert.Contains("timed out", result.Error);
			Assert.Null(result.Output);
		}

		Assert.Equal(onTime ? "test.commands.relay_answer" : "console.command.relay_timeout", Assert.Single(console.Lines.Skip(before)).Key);
		network.Advance(1);
		guest.Services.GetRequiredService<ModService>().Update();
		Assert.Single(results);
		Assert.Single(console.Lines.Skip(before));
	}

	[Fact]
	public void EndingTheSessionForgetsUnansweredCommands()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		_ = host.Services.GetRequiredService<ICommandControl>();
		var console = guest.Services.GetRequiredService<ICommandControl>();
		network.SetFaults(HostId, GuestId, new LinkFaults { DropMessageId = NetMsg.ModCommandResult });
		Assert.True(console.TryExecute("/crelay pending"));
		guest.Session.EndSession();
		network.Advance(ModCommandPolicy.CommandRequestTimeoutMs);
		guest.Services.GetRequiredService<ModService>().Update();
		Assert.DoesNotContain(console.Lines, line => line.Key == "console.command.relay_timeout");
		Assert.True(console.TryExecute("/crelay offline"));
		Assert.Equal("console.command.relay_unavailable", console.Lines[^1].Key);
	}

	[Fact]
	public void AHostWithoutItsConsole_RefusesTheRelayedLineInsteadOfDroppingIt()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		_ = CommandMod(host);

		Assert.True(guest.Services.GetRequiredService<ICommandControl>().TryExecute("/crelay x"));

		Assert.Contains(
			guest.Services.GetRequiredService<ICommandControl>().Lines,
			line => line.Key == "console.command.relay_not_hosted");
	}

	private static TestCommandMod CommandMod(TestNode node) =>
		(TestCommandMod)node.Services.GetRequiredService<ModService>().LoadedMods.Single(m => m is TestCommandMod);
}
