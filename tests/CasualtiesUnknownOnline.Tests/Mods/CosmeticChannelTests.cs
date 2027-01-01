using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SkinSyncMod;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Mods;
using CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Mods;

public sealed class CosmeticChannelTests
{
	[Fact]
	public void GuestsCanExchangeCosmeticsThroughAnUnmodifiedHostAfterRosterArrival()
	{
		const ulong HostId = 1001;
		const ulong GuestId = 2001;
		const ulong other = 2002;
		const ulong LobbyId = 9001;
		var registry = new ModRegistry(NullLogger<ModRegistry>.Instance);
		var skin = Assert.Single(registry.Discover([typeof(SkinMod).Assembly])).Manifest;
		registry.IsDiscoveryComplete = true;
		var clock = new FakeClock();
		var network = new FakeNetwork(clock: clock);
		var hostSteam = new FakeSteamService(HostId) { LobbyOwner = HostId, LobbyMembers = [HostId] };
		using var host = TestNode.Create(HostId, network, hostSteam, clock, pumpFirstFrame: true,
			extraRegistrations: services => TestNode.UseMods(services));
		using var guest = Guest(GuestId);
		using var recipient = Guest(other);
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, GuestId, other];
		guest.Steam.FireLobbyEntered(LobbyId);
		recipient.Steam.FireLobbyEntered(LobbyId);

		Assert.Empty(host.Services.GetRequiredService<ModService>().CurrentModManifests);
		Assert.Equal(2, host.Session.Members.Count(m => m.CosmeticChannels.Contains(skin.Id)));
		var source = guest.Services.GetRequiredService<ModChannel>();
		var target = recipient.Services.GetRequiredService<ModChannel>();
		var adapter = new ModNetworkAdapter(source, skin, NullLogger.Instance);
		var received = new List<ModValue>();
		target.ModMessageReceived += (sender, frame) =>
		{
			Assert.Equal(HostId, sender);
			Assert.True(target.TryDeliverCosmetic(sender, frame, out var origin));
			Assert.Equal(GuestId, origin);
			Assert.True(ModValueCodec.TryDecode(frame.Payload, ModChannel.MaxPayloadBytes, out var value, out var refusal), refusal);
			received.Add(value!);
		};
		var slice = ModValue.Binary(new byte[16384 + 11]);
		// In the lobby only the host is known. A local announcement before
		// roster backfill cannot target an unknown member.
		adapter.SendCosmetic(other, slice);
		Assert.Empty(received);
		host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		guest.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		recipient.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene");
		host.Update();
		Assert.Contains(guest.Session.Members, m => m.SteamId == other);
		Assert.Contains(recipient.Session.Members, m => m.SteamId == GuestId);
		adapter.SendCosmetic(other, slice);
		Assert.Equal(slice, Assert.Single(received));

		TestNode Guest(ulong id)
		{
			var steam = new FakeSteamService(id) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId, other] };
			return TestNode.Create(id, network, steam, clock, pumpFirstFrame: true, extraRegistrations: services =>
			{
				TestNode.UseMods(services);
				services.Replace(ServiceDescriptor.Singleton<IModListProvider>(registry));
			});
		}
	}

	[Fact]
	public void HostWithoutModRelaysOnlyBetweenParticipantsAndStampsTheOrigin()
	{
		const string id = "outfit";
		var network = new FakeNetwork();
		var host = new FakeSessionControl();
		var receiver = new FakeSessionControl { Role = SessionRole.Guest, LocalSteamId = 3 };
		var guest = new FakeSessionControl { Role = SessionRole.Guest, LocalSteamId = 2 };
		var source = host.AddMember(2, "Source");
		var target = host.AddMember(3, "Target");
		receiver.AddMember(1, "Host");
		receiver.AddMember(2, "Source");
		guest.AddMember(1, "Host");
		guest.AddMember(3, "Target");
		var hostWire = new FakeTransport(1, network);
		var guestWire = new FakeTransport(2, network);
		var targetWire = new FakeTransport(3, network);
		var relay = Channel(host, hostWire);
		var a = Channel(guest, guestWire);
		var b = Channel(receiver, targetWire);
		var frames = new List<ModMessageMsg>();
		hostWire.MessageReceived += (sender, bytes) =>
			Assert.False(relay.TryDeliverCosmetic(sender, NetPacket.DecodePayload<ModMessageMsg>(bytes), out _));
		targetWire.MessageReceived += (sender, bytes) =>
		{
			var frame = NetPacket.DecodePayload<ModMessageMsg>(bytes);
			Assert.True(b.TryDeliverCosmetic(sender, frame, out var caller));
			Assert.Equal(2UL, caller);
			frames.Add(frame);
		};
		a.SendCosmetic(id, 3, [1]);
		source.CosmeticChannels.Add(id);
		a.SendCosmetic(id, 3, [2]);
		Assert.Empty(frames);
		target.CosmeticChannels.Add(id);
		a.SendCosmetic(id, 3, [3]);
		var received = Assert.Single(frames);
		Assert.Equal(new byte[] { 3 }, received.Payload);
		Assert.False(b.TryDeliverCosmetic(2, received, out _));
		Assert.False(relay.TryDeliverCosmetic(2, received, out _));
		Assert.False(relay.TryDeliverCosmetic(2, new ModMessageMsg
		{
			ModId = id,
			Payload = [4],
			CosmeticTarget = 3,
			PacketId = "rule",
		}, out _));
		source.Handshaken = false;
		a.SendCosmetic(id, 3, [5]);
		Assert.Single(frames);
	}

	private static ModChannel Channel(FakeSessionControl session, FakeTransport wire)
	{
		var monitor = new NetworkTrafficMonitor(new FakeClock(), NullLogger<NetworkTrafficMonitor>.Instance);
		return new ModChannel(session, new PacketSender(wire, monitor), NullLogger<ModChannel>.Instance);
	}
}
