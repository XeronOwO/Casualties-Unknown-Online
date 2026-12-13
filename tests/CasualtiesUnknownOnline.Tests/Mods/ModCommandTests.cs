using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

/// <summary>
/// The Phase 4b host-command domain over the real session stack: host-local
/// execution is synchronous, a guest's request executes ONLY on the host's
/// copy of the mod and the directed result settles the guest callback,
/// permission-less mods cannot register/execute commands, malformed or unknown
/// requests produce framework failure results (or are dropped when unrouteable),
/// handler exceptions become failure results, results are capped, a request whose
/// result never arrives fails on the policy deadline (drop and loss alike), the
/// per-mod pending map is capped and drains on that deadline, and pending callbacks
/// are settled when the session ends.
/// </summary>
[Trait("Category", "Integration")]
public class ModCommandTests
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
	public void HostLocalCommand_RunsSynchronously_WithHostRequester()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = CommandMod(host);

		IModCommandResult? result = null;
		var accepted = mod.Context!.Commands.TryExecute("echo", ["a", "b"], r => result = r);

		Assert.True(accepted);
		Assert.NotNull(result);
		Assert.True(result!.Success);
		Assert.Equal("a b", result.Output);
		Assert.Equal(HostId, result.RequesterSteamId);
		var execution = Assert.Single(mod.Executions);
		Assert.Equal("echo", execution.Name);
		Assert.Equal(["a", "b"], execution.Arguments);
		Assert.Equal(HostId, execution.Requester);
	}

	[Fact]
	public void GuestRequest_ExecutesOnlyOnHostCopy_AndReturnsDirectedResult()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var guestMod = CommandMod(guest);
		var hostMod = CommandMod(host);

		IModCommandResult? result = null;
		var accepted = guestMod.Context!.Commands.TryExecute("echo", ["hello", "guest"], r => result = r);

		Assert.True(accepted);
		Assert.NotNull(result);
		Assert.True(result!.Success);
		Assert.Equal("hello guest", result.Output);
		Assert.Equal(GuestId, result.RequesterSteamId);
		Assert.Equal([(GuestId, "hello guest")], hostMod.Executions.Select(e => (e.Requester, string.Join(" ", e.Arguments))).ToList());
		Assert.Empty(guestMod.Executions); // the guest NEVER runs the command locally
	}

	[Fact]
	public void FailedSend_RefusesWithoutReservingASlotOrInvokingTheCallback()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		var commands = CommandMod(guest).Context!.Commands;
		var refused = new List<IModCommandResult>();
		network.SetFaults(GuestId, HostId, new LinkFaults { Down = true });
		for (var i = 0; i < ModCommandPolicy.MaxPendingRequests; i++)
		{
			Assert.False(commands.TryExecute("echo", ["down"], refused.Add));
		}

		Assert.Empty(refused);
		Assert.Empty(CommandMod(host).Executions);
		network.ClearFaults(GuestId, HostId);
		var accepted = new List<IModCommandResult>();
		Assert.True(commands.TryExecute("echo", ["restored"], accepted.Add));
		Assert.Equal("restored", Assert.Single(accepted).Output);

		network.Advance(ModCommandPolicy.CommandRequestTimeoutMs);
		guest.Services.GetRequiredService<ModService>().Update();
		guest.Session.EndSession();
		Assert.Empty(refused);
	}

	[Fact]
	public void GuestHostAction_ExecutesOnHost_WithGuestAsRequester()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);

		IModCommandResult? result = null;
		var accepted = CommandMod(guest).Context!.Commands.TryExecute("hostaction", [], r => result = r);

		Assert.True(accepted);
		Assert.True(result!.Success);
		Assert.Equal($"host:{GuestId}", result.Output);
		Assert.Equal(GuestId, CommandMod(host).Executions.Single().Requester);
	}

	[Fact]
	public void ThrowingHandler_BecomesFailureResult_NotAFrameworkException()
	{
		var (_, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);

		IModCommandResult? result = null;
		var accepted = CommandMod(guest).Context!.Commands.TryExecute("fail", [], r => result = r);

		Assert.True(accepted);
		Assert.False(result!.Success);
		Assert.Contains("test.commands fail always throws", result.Error);
		Assert.True(string.IsNullOrEmpty(result.Output));
	}

	[Fact]
	public void PermissionlessMod_RegistrationAndExecutionRefused()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);

		foreach (var node in new[] { host, guest })
		{
			var mod = PermissionlessMod(node);
			Assert.False(mod.OrdinaryRegistration, "RegisterCommand must be explicit");
			Assert.False(mod.HostActionRegistration, "ExecuteHostAction must be explicit");
			Assert.False(mod.Context!.Commands.IsRegistered("ordinary"));
			Assert.False(mod.Context.Commands.TryExecute("ordinary", [], _ => Assert.Fail("a refused execution must not invoke its callback")));
		}
	}

	[Fact]
	public void UnknownCommand_RefusedAtTheSender_WithoutACallback()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		foreach (var node in new[] { host, guest })
		{
			Assert.False(CommandMod(node).Context!.Commands.TryExecute("missing", [], _ => Assert.Fail("a refused execution must not invoke its callback")));
		}
	}

	[Fact]
	public void ArgumentShapeOverCaps_RefusedAtTheSender()
	{
		var (_, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var tooMany = Enumerable.Range(0, ModCommandPolicy.MaxArgumentCount + 1).Select(_ => "a").ToArray();
		var tooLong = new[] { new string('a', ModCommandPolicy.MaxArgumentLength + 1) };

		Assert.False(CommandMod(guest).Context!.Commands.TryExecute("echo", tooMany, _ => Assert.Fail("over-cap arguments must be refused")));
		Assert.False(CommandMod(guest).Context!.Commands.TryExecute("echo", tooLong, _ => Assert.Fail("over-long arguments must be refused")));
	}

	[Fact]
	public void HandlerOutput_IsClampedToPolicyCap()
	{
		var (host, _) = TestNode.CreatePair(HostId, GuestId, LobbyId);

		IModCommandResult? result = null;
		var accepted = CommandMod(host).Context!.Commands.TryExecute("long", [], r => result = r);

		Assert.True(accepted);
		Assert.Equal(ModCommandPolicy.MaxOutputLength, result!.Output!.Length);
	}

	[Fact]
	public void UnknownCommandRequestFromGuest_GetsFailureResult()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var received = RecordInbound(guest);

		host.Services.GetRequiredService<ModService>().FireModCommandRequestReceived(GuestId, new ModCommandRequestMsg
		{
			RequestId = 42,
			ModId = "test.commands",
			Name = "missing",
		});

		var result = NetPacket.DecodePayload<ModCommandResultMsg>(received.Single().Frame);
		Assert.False(result.Success);
		Assert.Equal("command not registered", result.Error);
		Assert.Equal(42u, result.RequestId);
	}

	[Fact]
	public void MalformedRequestShape_IsDroppedWithoutAResult()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var received = RecordInbound(guest);

		host.Services.GetRequiredService<ModService>().FireModCommandRequestReceived(GuestId, new ModCommandRequestMsg
		{
			RequestId = 7,
			ModId = "test.commands",
			Name = "echo",
			Arguments = [.. Enumerable.Range(0, ModCommandPolicy.MaxArgumentCount + 1).Select(_ => "x")],
		});

		Assert.Empty(received);
	}

	[Theory]
	[InlineData(42, null)]
	[InlineData(0, "badalias")]
	public void UnknownRegistryOrAliasOnModApiFrame_NeverInvokesAnApiHandler(int source, string? alias)
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var received = RecordInbound(guest);
		host.Services.GetRequiredService<ModService>().FireModCommandRequestReceived(GuestId, new ModCommandRequestMsg
		{
			RequestId = 42,
			ModId = "test.commands",
			Name = "echo",
			Alias = alias,
			SourceKind = source,
		});

		Assert.Empty(CommandMod(host).Executions);
		Assert.Empty(received);
	}

	[Fact]
	public void ResultsForAnUnknownRequestNameOrRegistryDoNotConsumeThePendingCallback()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		var frames = RecordInbound(host);
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = 20 });
		var results = new List<IModCommandResult>();
		Assert.True(CommandMod(guest).Context!.Commands.TryExecute("echo", ["correct"], results.Add));
		var request = NetPacket.DecodePayload<ModCommandRequestMsg>(Assert.Single(frames).Frame);
		var service = guest.Services.GetRequiredService<ModService>();

		var result = new ModCommandResultMsg
		{
			RequestId = request.RequestId + 1,
			ModId = "test.commands",
			Name = "echo",
			Success = true,
			Output = "unmatched",
		};
		service.FireModCommandResultReceived(HostId, result);
		result.RequestId = request.RequestId;
		result.Name = "hostaction";
		service.FireModCommandResultReceived(HostId, result);
		result.Name = "echo";
		result.SourceKind = 42;
		service.FireModCommandResultReceived(HostId, result);
		Assert.Empty(results);
		network.Advance(20);
		Assert.Equal("correct", Assert.Single(results).Output);
	}

	[Fact]
	public void SessionEnded_SettlesPendingRequestWithFailure()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var (_, guest) = CreateSessionPair(clock, network);

		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = 10_000 });
		IModCommandResult? result = null;
		var accepted = CommandMod(guest).Context!.Commands.TryExecute("echo", ["pending"], r => result = r);

		Assert.True(accepted);
		Assert.Null(result); // the result is still in flight

		guest.Session.EndSession();

		Assert.NotNull(result);
		Assert.False(result!.Success);
		Assert.Equal("session ended", result.Error);

		network.Advance(20_000); // the late result arrives after the pending entry is gone — dropped
		Assert.Equal("session ended", result.Error);
	}

	[Fact]
	public void GuestRequest_ResultIsDirected_NeverBroadcast()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		var g1Steam = new FakeSteamService(GuestId) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId, 2002] };
		var g2Steam = new FakeSteamService(2002) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId, 2002] };
		var host = TestNode.Create(HostId, network, hostSteam, clock, pumpFirstFrame: true);
		var g1 = TestNode.Create(GuestId, network, g1Steam, clock, pumpFirstFrame: true);
		var g2 = TestNode.Create(2002, network, g2Steam, clock, pumpFirstFrame: true);
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId, 2002];
		g1.Steam.FireLobbyEntered(LobbyId);
		g2.Steam.FireLobbyEntered(LobbyId);

		var g1Frames = RecordInbound(g1);
		var g2Frames = RecordInbound(g2);

		IModCommandResult? result = null;
		CommandMod(g1).Context!.Commands.TryExecute("echo", ["directed"], r => result = r);

		Assert.True(result!.Success);
		Assert.Single(g1Frames);
		Assert.Empty(g2Frames);
	}

	[Fact]
	public void CommandRequestFloodOverBurst_IsDropped()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var frames = RecordInbound(guest);
		var modService = host.Services.GetRequiredService<ModService>();

		for (var i = 0; i < ModRateLimitPolicy.CommandRequestBurst + 1; i++)
		{
			modService.FireModCommandRequestReceived(GuestId, new ModCommandRequestMsg
			{
				RequestId = (uint)i,
				ModId = "test.commands",
				Name = "echo",
			});
		}

		Assert.Equal(ModRateLimitPolicy.CommandRequestBurst, frames.Count);
		Assert.Equal(ModRateLimitPolicy.CommandRequestBurst, CommandMod(host).Executions.Count);
	}

	[Fact]
	public void RequestWithNoResult_FailsOnTheDeadline_NotAtSessionEnd()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var (host, guest) = CreateSessionPair(clock, network);

		// The result frame is delayed far past the deadline: for the requester the request is lost.
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = ModCommandPolicy.CommandRequestTimeoutMs * 4 });
		var results = new List<IModCommandResult>();
		var accepted = CommandMod(guest).Context!.Commands.TryExecute("echo", ["lost"], results.Add);

		Assert.True(accepted);
		Assert.Empty(results); // the host ran it; the result is still in flight

		clock.Advance(ModCommandPolicy.CommandRequestTimeoutMs - 1);
		guest.Update();
		Assert.Empty(results); // one millisecond before the deadline the request is still pending

		clock.Advance(1);
		guest.Update();

		var result = Assert.Single(results);
		Assert.False(result.Success);
		Assert.Equal("echo", result.Name);
		Assert.Contains("timed out", result.Error);

		network.Advance(ModCommandPolicy.CommandRequestTimeoutMs * 4); // the late result finds no pending entry — dropped, never a second settlement
		Assert.Single(results);
		Assert.Null(result.Output);

		var execution = Assert.Single(CommandMod(host).Executions); // the host DID run it: only its answer was lost
		Assert.Equal("echo", execution.Name);
		Assert.Equal(["lost"], execution.Arguments);
	}

	[Fact]
	public void RateLimitedRequest_FailsOnTheDeadline_WithAnObservableReason()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var (_, guest) = CreateSessionPair(clock, network);

		// Spend the host's per-guest burst on requests that DO resolve, then send one more:
		// the host drops it by policy, so no result frame is ever sent back.
		for (var i = 0; i < ModRateLimitPolicy.CommandRequestBurst; i++)
		{
			Assert.True(CommandMod(guest).Context!.Commands.TryExecute("echo", [$"burst{i}"], _ => { }));
		}

		var results = new List<IModCommandResult>();
		Assert.True(CommandMod(guest).Context!.Commands.TryExecute("echo", ["over-burst"], results.Add));
		Assert.Empty(results); // no result, no immediate failure — the deadline is the only settlement

		clock.Advance(ModCommandPolicy.CommandRequestTimeoutMs);
		guest.Update();

		var result = Assert.Single(results);
		Assert.False(result.Success);
		Assert.Contains("timed out", result.Error);
	}

	[Fact]
	public void PendingBurstOverTheCap_IsRefusedAtTheSender_AndTheMapDrainsOnTheDeadline()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var (_, guest) = CreateSessionPair(clock, network);

		// No result can come back, so every accepted request stays pending.
		network.SetFaults(HostId, GuestId, new LinkFaults { DelayMs = ModCommandPolicy.CommandRequestTimeoutMs * 4 });
		var results = new List<IModCommandResult>();
		var accepted = 0;
		for (var i = 0; i < ModCommandPolicy.MaxPendingRequests + 3; i++)
		{
			if (CommandMod(guest).Context!.Commands.TryExecute("echo", [$"burst{i}"], results.Add))
			{
				accepted++;
			}
		}

		Assert.Equal(ModCommandPolicy.MaxPendingRequests, accepted); // the cap bounds the pending map
		Assert.Empty(results); // a refused call does not invoke its callback, and nothing has timed out yet

		clock.Advance(ModCommandPolicy.CommandRequestTimeoutMs);
		guest.Update();

		Assert.Equal(ModCommandPolicy.MaxPendingRequests, results.Count);
		Assert.All(results, r => Assert.False(r.Success));

		// The map drained on the deadline, so a fresh request is accepted again.
		Assert.True(CommandMod(guest).Context!.Commands.TryExecute("echo", ["after"], results.Add));
	}

	[Fact]
	public void SettledRequest_IsNeverReplacedByALaterDeadlineSweep()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var (_, guest) = CreateSessionPair(clock, network);

		var results = new List<IModCommandResult>();
		Assert.True(CommandMod(guest).Context!.Commands.TryExecute("echo", ["ok"], results.Add));
		var result = Assert.Single(results);
		Assert.True(result.Success);
		Assert.Equal("ok", result.Output);

		clock.Advance(ModCommandPolicy.CommandRequestTimeoutMs * 2);
		guest.Update();

		Assert.Single(results); // a settled request is never settled twice
		Assert.True(result.Success);
	}

	private static (TestNode Host, TestNode Guest) CreateSessionPair(FakeClock clock, FakeNetwork network)
	{
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		var guestSteam = new FakeSteamService(GuestId) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId] };
		var host = TestNode.Create(HostId, network, hostSteam, clock, pumpFirstFrame: true);
		var guest = TestNode.Create(GuestId, network, guestSteam, clock, pumpFirstFrame: true);
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];
		guest.Steam.FireLobbyEntered(LobbyId);
		return (host, guest);
	}

	private static List<(ulong Sender, byte[] Frame)> RecordInbound(TestNode node)
	{
		var frames = new List<(ulong Sender, byte[] Frame)>();
		node.Transport.MessageReceived += (sender, frame) => frames.Add((sender, frame));
		return frames;
	}
}
