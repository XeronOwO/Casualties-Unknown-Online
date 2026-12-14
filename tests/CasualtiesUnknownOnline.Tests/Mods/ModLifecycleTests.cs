using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline.Tests.Mods;

/// <summary>
/// The mod lifecycle over the real session stack: the first-frame discovery
/// runs Bind → Initialize → Start in that same frame (Update from then on),
/// every stage is exception-isolated (a throwing mod never kills the pump),
/// and a mod can read the current session even if discovery preceded the lobby.
/// </summary>
[Trait("Category", "Integration")]
public class ModLifecycleTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	private static TestEchoMod EchoOf(TestNode node) =>
		(TestEchoMod)node.Services.GetRequiredService<ModService>().LoadedMods.Single(m => m is TestEchoMod);

	[Fact]
	public void DiscoveryFrame_RunsBindInitializeStart_ThenUpdatePerFrame()
	{
		// CreatePair pumps the first frame before the handshake — the standard
		// setup, where discovery precedes the session. The discovery frame runs
		// the four stages (Bind/Initialize/Start + the frame's own Update
		// forwarding) in one frame; Update from then on.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);

		var mod = EchoOf(guest);
		Assert.Equal(["Bind", "Initialize", "Start", "Update"], mod.Lifecycle);
		Assert.Equal(1, mod.UpdateCount);

		guest.Update();
		Assert.Equal(2, mod.UpdateCount);
	}

	[Fact]
	public void Discovery_RunsExactlyOnce_SameInstance()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var first = EchoOf(guest);

		guest.Update(); // a second frame must not re-discover
		Assert.Same(first, EchoOf(guest));
	}

	[Fact]
	public void ThrowingMod_Isolated_OtherModsContinue()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var throwing = (TestThrowingMod)guest.Services.GetRequiredService<ModService>()
			.LoadedMods.Single(m => m is TestThrowingMod);

		// The discovery frame's own Update already threw once (isolated) — the
		// pump survives and the sibling mod keeps ticking.
		Assert.Equal(1, throwing.UpdateAttempts);
		Assert.Equal(1, EchoOf(guest).UpdateCount);

		guest.Update();
		Assert.Equal(2, throwing.UpdateAttempts);
		Assert.Equal(2, EchoOf(guest).UpdateCount);
	}

	[Fact]
	public void GuestBindDuringStartup_PrecedesTheFirstHandshake()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		var guestSteam = new FakeSteamService(GuestId) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId] };
		var host = TestNode.Create(HostId, network, hostSteam, clock, pumpFirstFrame: true);
		var guest = TestNode.Create(GuestId, network, guestSteam, clock);
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];
		guest.Steam.FireLobbyEntered(LobbyId);
		Assert.False(guest.Session.SessionActive);

		guest.Update();

		var session = EchoOf(guest).Context!.Session;
		Assert.False(session.SessionActive);
		Assert.False(session.IsHost);
		Assert.Equal(GuestId, session.LocalSteamId);
		Assert.Equal(HostId, session.HostSteamId);
		guest.Update();
		Assert.True(guest.Session.SessionActive);
		Assert.True(EchoOf(guest).Context!.Session.SessionActive);
		Assert.False(session.SessionActive);
	}

	[Fact]
	public void HostBindAfterLobbyCreation_SnapshotShowsHostActive()
	{
		// The host side never fires SessionActivated (it activated at lobby
		// creation, not via a handshake) — the snapshot is how a host mod learns
		// the session is live.
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		var host = TestNode.Create(HostId, network, hostSteam, clock);
		host.Steam.FireLobbyCreated(LobbyId);

		host.Update(); // discovery after the lobby exists

		var session = EchoOf(host).Context!.Session;
		Assert.True(session.SessionActive);
		Assert.True(session.IsHost);
		Assert.Equal(HostId, session.HostSteamId);
	}

	[Fact]
	public void SessionReadsFollowLobbyChangesAndPreviouslyReadSnapshotsStayStable()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var context = EchoOf(host).Context!;
		var room = context.Session;
		Assert.True(room.SessionActive && room.IsHost);
		Assert.Equal(HostId, room.HostSteamId);
		Assert.Equal([GuestId], room.MemberSteamIds);
		Assert.False(EchoOf(guest).Context!.Session.IsHost);

		host.Session.EndSession();
		Assert.False(context.Session.SessionActive);
		Assert.True(context.Session.IsHost);
		Assert.Equal(0UL, context.Session.HostSteamId);
		Assert.Empty(context.Session.MemberSteamIds);
		Assert.True(room.SessionActive && room.IsHost);
		Assert.Equal([GuestId], room.MemberSteamIds);

		host.Steam.FireLobbyLeft(LobbyId);
		Assert.False(context.Session.IsHost);
		host.Steam.LobbyMembers = [HostId];
		host.Steam.FireLobbyCreated(LobbyId + 1);
		Assert.True(context.Session.IsHost);
		Assert.Empty(context.Session.MemberSteamIds);
	}

	[Fact]
	public void SessionEnded_FiresToEveryMod()
	{
		// CreatePair already created the host lobby — the host session exists.
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var ended = 0;
		EchoOf(host).Context!.SessionEnded += () => ended++;

		host.Session.EndSession(); // internal, InternalsVisibleTo

		Assert.Equal(1, ended);
	}

	[Fact]
	public void PlayerJoined_FiresPerMemberAfterDiscovery()
	{
		// g2 joins AFTER the discovery frame — its MemberAdded is a live event
		// (the earlier g1 join happened before discovery and is covered by the
		// snapshot instead).
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		var g1Steam = new FakeSteamService(1002) { LobbyOwner = HostId, LobbyMembers = [HostId, 1002] };
		var host = TestNode.Create(HostId, network, hostSteam, clock, pumpFirstFrame: true);
		var g1 = TestNode.Create(1002, network, g1Steam, clock, pumpFirstFrame: true);
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 1002];
		g1.Steam.FireLobbyEntered(LobbyId);

		var joined = new List<ulong>();
		EchoOf(host).Context!.PlayerJoined += id => joined.Add(id);

		// g2 joins late — after the mods are already bound.
		var g2Steam = new FakeSteamService(GuestId) { LobbyOwner = HostId, LobbyMembers = [HostId, 1002, GuestId] };
		var g2 = TestNode.Create(GuestId, network, g2Steam, clock, pumpFirstFrame: true);
		host.Steam.LobbyMembers = [HostId, 1002, GuestId];
		g2.Steam.FireLobbyEntered(LobbyId);

		Assert.Equal([GuestId], joined);
	}

	[Fact]
	public void PlayerLeft_FiresWhenHostRemovesMember()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var left = 0ul;
		EchoOf(host).Context!.PlayerLeft += id => left = id;

		((ISessionControl)host.Session).RemoveGuestMember(GuestId);

		Assert.Equal(GuestId, left);
	}

	[Fact]
	public void StopAndDispose_ReverseOrder_PerMod()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		var mod = EchoOf(guest); // take the reference before the container dies

		guest.Dispose(); // TestNode.Dispose runs Stop then the container disposes

		Assert.Equal("Stop", mod.Lifecycle[mod.Lifecycle.Count - 2]);
		Assert.Equal("Dispose", mod.Lifecycle[mod.Lifecycle.Count - 1]); // the idempotent dispose runs once
	}
}
