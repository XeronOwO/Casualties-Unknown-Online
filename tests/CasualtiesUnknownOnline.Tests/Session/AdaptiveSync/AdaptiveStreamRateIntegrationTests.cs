using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Configuration;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic;
using CasualtiesUnknownOnline.Runtime.Session.Tutorial;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session.AdaptiveSync;

/// <summary>
/// End-to-end proof that the Stage 1 adaptive rate service actually moves the
/// production host fan-out: with a high-RTT peer-health observation, the
/// loss-tolerant overwrite streams (player, enemy, tutorial claw) must send at
/// a reduced cadence over the real fake network. Reliable/control traffic is
/// not routed through this service and is intentionally untouched.
/// </summary>
[Trait("Category", "Integration")]
public class AdaptiveStreamRateIntegrationTests
{
	private const ulong HostId = 1001;
	private const ulong GuestId = 2001;
	private const ulong LobbyId = 9001;

	[Fact]
	public void ASlowGuestDoesNotReduceAnotherGuestsPlayerEnemyOrClawStream()
	{
		const ulong other = 3001;
		var (host, slow, network) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId);
		using (host)
		using (slow)
		{
			var steam = new FakeSteamService(other) { LobbyOwner = HostId, LobbyMembers = [HostId, GuestId, other] };
			using var fast = TestNode.Create(other, network, steam, host.Clock, pumpFirstFrame: true);
			host.Steam.LobbyMembers = [HostId, GuestId, other];
			fast.Steam.FireLobbyEntered(LobbyId);
			foreach (var node in new[] { host, slow, fast })
			{
				node.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene", new NetVector2(1f, 2f));
			}

			host.Update();
			var monitor = host.Services.GetRequiredService<NetworkTrafficMonitor>();
			monitor.RecordPingSent(GuestId, sendTicks: 1000, nowMs: 1000);
			monitor.RecordPong(GuestId, rttMs: 500f, echoTicks: 1000);
			host.Services.GetRequiredService<ITutorialClawControl>().PublishTutorialClawState(
				new TutorialClawStateMsg { HandPosX = 1f, HandPosY = 2f });
			var slowCounts = Count(slow);
			var fastCounts = Count(fast);
			for (var t = 0; t < 1000; t += 10)
			{
				host.Clock.Advance(10);
				host.Update();
			}

			for (var i = 0; i < 3; i++)
			{
				Assert.InRange(slowCounts[i], 1, 9);
				Assert.InRange(fastCounts[i], 19, 21);
			}
		}
	}

	[Fact]
	public void LiveCeilingsBelongOnlyToTheSender()
	{
		var outgoing = new MutableOptionsMonitor<StateStreamOptions>(new StateStreamOptions { StateStreamHz = 10 });
		var report = new MutableOptionsMonitor<StateStreamOptions>(new StateStreamOptions { StateStreamHz = 60 });
		var (host, guest, _) = TestNode.CreatePairWithNetwork(HostId, GuestId, LobbyId,
			extraRegistrations: s => s.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<StateStreamOptions>>(outgoing)),
			guestRegistrations: s => s.Replace(ServiceDescriptor.Singleton<IOptionsMonitor<StateStreamOptions>>(report)));
		using (host)
		using (guest)
		{
			host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene", new NetVector2(1f, 2f));
			guest.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene", new NetVector2(3f, 4f));
			host.Update();
			guest.Update();
			var onHost = Count(host);
			var onGuest = Count(guest);
			Tick();
			Assert.InRange(onHost[0], 59, 61);
			Assert.InRange(onGuest[0], 9, 11);
			outgoing.Set(new StateStreamOptions { StateStreamHz = 30 });
			report.Set(new StateStreamOptions { StateStreamHz = 10 });
			onGuest[0] = 0;
			onHost[0] = 0;
			Tick();
			Assert.InRange(onHost[0], 9, 11);
			Assert.InRange(onGuest[0], 27, 31);

			void Tick()
			{
				for (var t = 0; t < 1000; t += 5)
				{
					host.Clock.Advance(5);
					host.Update();
					guest.Update();
				}
			}
		}
	}

	private static int[] Count(TestNode receiver)
	{
		var counts = new int[3];
		receiver.Transport.MessageReceived += (_, frame) =>
		{
			if (frame.Length > 0 && frame[0] == (byte)NetMsg.TutorialClawState)
			{
				counts[2]++;
			}
			else if (frame.Length > 0 && frame[0] == (byte)NetMsg.KernelEnvelope)
			{
				switch (NetPacket.DecodePayload<ProtocolFrame>(frame).StateStream?.Header.PayloadType)
				{
					case WirePayloadType.PlayerStateStream:
						counts[0]++;
						break;
					case WirePayloadType.EnemyStateStream:
						counts[1]++;
						break;
				}
			}
		};
		return counts;
	}

	[Fact]
	public void HighPeerRtt_ReducesLossTolerantStreamCadence()
	{
		var (host, guest) = TestNode.CreatePair(HostId, GuestId, LobbyId);
		using (host)
		using (guest)
		{
			host.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene", new NetVector2(1f, 2f));
			guest.Session.ReportSceneState(SceneStateType.InWorld, "SampleScene", new NetVector2(3f, 4f));

			// First pump starts member sync and sends join snapshots; count from
			// the next pump so the measured window is the steady-state cadence.
			host.Update();

			var hostMonitor = host.Services.GetRequiredService<NetworkTrafficMonitor>();
			hostMonitor.RecordPingSent(GuestId, sendTicks: 1000, nowMs: 1000);
			hostMonitor.RecordPong(GuestId, rttMs: 500f, echoTicks: 1000);

			host.Services.GetRequiredService<ITutorialClawControl>().PublishTutorialClawState(
				new TutorialClawStateMsg
				{
					HandPosX = 1f,
					HandPosY = 2f,
					HandPosCurrentX = 3f,
					HandPosCurrentY = 4f,
					GrabKind = TutorialClawStateMsg.GrabNone,
					Material = TutorialClawStateMsg.MaterialOpen,
				});

			var counts = Count(guest);

			for (var elapsed = 0; elapsed < 1000; elapsed += 10)
			{
				host.Clock.Advance(10);
				host.Update();
			}

			// Critical pressure with priority 1: 20 Hz * 0.25 = 5 Hz.
			// With priority 2: 20 Hz * 0.15 = 3 Hz. The old fixed 20 Hz would
			// produce ~18-23 frames for player/enemy and ~18-23 for tutorial.
			Assert.InRange(counts[0], 1, 9);
			Assert.InRange(counts[1], 1, 9);
			Assert.InRange(counts[2], 1, 7);
		}
	}
}
