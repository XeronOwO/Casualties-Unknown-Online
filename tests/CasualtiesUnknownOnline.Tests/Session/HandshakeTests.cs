using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Steam;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

/// <summary>
/// The three-leg handshake over the fake network: lobby created (host
/// authority) → guest handshake → host ack → guest ack-ack — the exact code
/// path two processes take, with the lazy-session message swallow it retries.
/// </summary>
[Trait("Category", "Integration")]
public class HandshakeTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	internal static (FakeNetwork Network, TestNode Host, TestNode Guest) CreateHostAndGuest()
	{
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		var guestSteam = new FakeSteamService(GuestId) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId] };
		// pumpFirstFrame: the mod discovery scan must run before any handshake
		// (a handshake arriving before it is refused as "mod check pending").
		var host = TestNode.Create(HostId, network, hostSteam, clock, pumpFirstFrame: true);
		var guest = TestNode.Create(GuestId, network, guestSteam, clock, pumpFirstFrame: true);
		return (network, host, guest);
	}

	[Fact]
	public void HostLobby_EstablishesAuthorityBeforeAnyGuest()
	{
		var (_, host, _) = CreateHostAndGuest();

		host.Steam.FireLobbyCreated(LobbyId);

		Assert.Equal(SessionRole.Host, host.Session.Role);
		Assert.Equal(HostId, host.Session.HostSteamId);
		Assert.True(host.Session.SessionActive);
	}

	[Fact]
	public void Handshake_CompletesEndToEnd()
	{
		var (_, host, guest) = CreateHostAndGuest();
		var hostActivations = 0;
		host.Session.SessionActivated += () => hostActivations++;
		var guestActivations = 0;
		guest.Session.SessionActivated += () => guestActivations++;

		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId]; // the guest joined the lobby
		guest.Steam.FireLobbyEntered(LobbyId);

		var hostMember = host.Session.Members.Single(m => m.SteamId == GuestId);
		Assert.True(hostMember.Handshaken, "host must confirm the guest end-to-end (ack-ack)");
		var guestMember = guest.Session.Members.Single(m => m.SteamId == HostId);
		Assert.True(guestMember.Handshaken, "guest must count the host as handshaken on the ack");
		// SessionActivated fires once on the side that completes the handshake —
		// the guest. The host activated at lobby creation (SessionActive) and has
		// no handshake of its own, so its event never fires (by design).
		Assert.Equal(0, hostActivations);
		Assert.Equal(1, guestActivations);
	}

	[Fact]
	public void Handshake_FirstMessageSwallowed_RetriesAfterInterval()
	{
		var (network, host, guest) = CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];

		network.Unregister(HostId); // the lazy P2P session swallows the first handshake
		guest.Steam.FireLobbyEntered(LobbyId);
		Assert.Empty(host.Session.Members);

		network.Register(host.Transport); // the P2P session establishes
		guest.Clock.Advance(1100); // past the 1 s handshake retry interval (virtual time — same clock as the network and the host)
		guest.Update(); // RetryHandshakeIfNeeded re-sends

		Assert.True(host.Session.Members.Single(m => m.SteamId == GuestId).Handshaken);
	}

	[Fact]
	public void Handshake_WithEmptyDisplayName_IsRejectedByHost()
	{
		var (_, host, guest) = CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];
		guest.Steam.Personas[GuestId] = "";
		guest.Steam.FireLobbyEntered(LobbyId);

		Assert.DoesNotContain(host.Session.Members, m => m.SteamId == GuestId);
	}

	[Fact]
	public void Handshake_WithTooLongDisplayName_IsRejectedByHost()
	{
		var (_, host, guest) = CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];
		guest.Steam.Personas[GuestId] = new string('x', IpDisplayNamePolicy.MaxLength + 1);
		guest.Steam.FireLobbyEntered(LobbyId);

		Assert.DoesNotContain(host.Session.Members, m => m.SteamId == GuestId);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void QuickReconnect_ReplacesTheOldStreamWithoutDuplicatingMembership(bool stillInWorld)
	{
		var (_, host, guest) = CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];
		var joins = 0;
		((ISessionControl)host.Session).MemberAdded += _ => joins++;
		guest.Steam.FireLobbyEntered(LobbyId);
		host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		var server = host.Services.GetRequiredService<IEntitySyncControl>();
		var client = guest.Services.GetRequiredService<IEntitySyncControl>();
		var previous = Assert.Single(server.RemotePlayers).EntityId;

		// The host still holds the old connection during its disconnect grace period.
		guest.Steam.FireLobbyLeft(LobbyId);
		guest.Session.ReportSceneState(stillInWorld ? SceneStateType.InWorld : SceneStateType.InMenu, "Reentry");
		Assert.Single(server.RemotePlayers);
		guest.Steam.FireLobbyEntered(LobbyId);
		if (!stillInWorld)
		{
			Assert.Empty(server.RemotePlayers);
			guest.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		}

		Assert.Equal(1, joins);
		Assert.NotEqual(previous, Assert.Single(server.RemotePlayers).EntityId);
		Assert.Equal(server.LocalPlayer.EntityId, Assert.Single(client.RemotePlayers).EntityId);
		Assert.Equal(server.RemotePlayers[0].EntityId, client.LocalPlayer.EntityId);
	}

	[Fact]
	public void QuickReconnect_ThirdPlayerSeesTheDepartureAndNewIdentity()
	{
		using var world = ItemSimWorld.Create();
		world.Host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.G2.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		world.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		var observer = world.G2.Services.GetRequiredService<IEntitySyncControl>();
		var previous = observer.GetRemotePlayer(world.G1.SteamId)!.EntityId;
		world.G1.Steam.FireLobbyLeft(LobbyId);
		world.G1.Session.ReportSceneState(SceneStateType.InMenu, "Menu");
		world.G1.Steam.FireLobbyEntered(LobbyId);
		Assert.False(world.G2.Session.IsRemoteInWorld(world.G1.SteamId));

		world.G1.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		Assert.True(world.G2.Session.IsRemoteInWorld(world.G1.SteamId));
		var replacement = observer.GetRemotePlayer(world.G1.SteamId)!.EntityId;
		Assert.NotEqual(previous, replacement);
		Assert.Equal(world.G1.Services.GetRequiredService<IEntitySyncControl>().LocalPlayer.EntityId, replacement);
	}

	[Fact]
	public void RepeatedAckAck_DoesNotRefireMemberAdded()
	{
		// A retried handshake cycle re-delivers the AckAck — the member is
		// already Handshaken and MemberAdded must fire only on the
		// handshake→confirmed EDGE (every readiness subscriber — the item
		// domain's watermark grant, the Mod API's PlayerJoined — would
		// otherwise run again per retry). Found live in the two-process
		// verification: the join produced three PlayerJoined lines.
		var (network, host, guest) = CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId];
		var memberAdded = 0;
		((ISessionControl)host.Session).MemberAdded += _ => memberAdded++;
		guest.Steam.FireLobbyEntered(LobbyId);
		Assert.Equal(1, memberAdded);

		// The guest's retry cycle re-acks (reconnect-style duplicate).
		var sender = guest.Services.GetRequiredService<PacketSender>();
		sender.Send(HostId, NetMsg.HandshakeAckAck, new HandshakeAckAckMsg());
		sender.Send(HostId, NetMsg.HandshakeAckAck, new HandshakeAckAckMsg());

		Assert.Equal(1, memberAdded);
	}
}
