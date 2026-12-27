using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class DepartingPeerTests
{
	[Fact]
	public void AClosedLinkReceivesNoWritesWhileTheRosterStillContainsIt()
	{
		var transport = new DirectLink();
		var traffic = new NetworkTrafficMonitor(new FakeClock(), NullLogger<NetworkTrafficMonitor>.Instance);
		var sender = new PacketSender(transport, traffic);
		var ping = PingMsg.At(1);
		for (var i = 0; i < 584; i++)
		{
			Assert.Equal((1, 0), sender.SendToAll([2, 3], NetMsg.Ping, ping));
		}

		Assert.False(sender.TrySend(2, NetMsg.Ping, ping));
		Assert.Equal((0, 0), sender.SendToAll([2, 3], NetMsg.Ping, ping, excludeSteamId: 3));
		Assert.Equal(584, transport.Writes.Count);
		Assert.All(transport.Writes, id => Assert.Equal(3ul, id));
		Assert.Equal(584, traffic.CurrentWindow.SendCount);
		Assert.Equal(0, traffic.CurrentWindow.FailedSendCount);
		Assert.False(traffic.CurrentWindow.ByPeer.ContainsKey(2));

		transport.Restored = true;
		Assert.True(sender.TrySend(2, NetMsg.Ping, ping));
		Assert.Equal((2, 0), sender.SendToAll([2, 3], NetMsg.Ping, ping));
		Assert.Equal(2, traffic.CurrentWindow.ByPeer[2].SendCount);
	}

	[Fact]
	public void ARefusalOnAnOpenLinkStillCounts()
	{
		var transport = new DirectLink { Restored = true, Refuse = true };
		var traffic = new NetworkTrafficMonitor(new FakeClock(), NullLogger<NetworkTrafficMonitor>.Instance);
		var sender = new PacketSender(transport, traffic);
		Assert.Equal((1, 1), sender.SendToAll([2, 3], NetMsg.Ping, PingMsg.At(1)));
		Assert.False(sender.TrySend(2, NetMsg.Ping, PingMsg.At(2)));
		Assert.Equal(2, traffic.CurrentWindow.ByPeer[2].FailedSendCount);
		Assert.Equal(1, traffic.CurrentWindow.ByPeer[3].SendCount);
	}

	private sealed class DirectLink : INetworkTransport, IPeerDisconnectSource
	{
		internal List<ulong> Writes { get; } = [];
		internal bool Restored { get; set; }
		internal bool Refuse { get; init; }

		public event Action<ulong, byte[]>? MessageReceived { add { } remove { } }
		public event Action<ulong>? PeerDisconnected { add { } remove { } }

		public bool IsConnected(ulong peer) => peer == 3 || Restored;

		public bool SendTo(ulong steamId, byte[] data, bool reliable)
		{
			Writes.Add(steamId);
			return IsConnected(steamId) && (steamId == 3 || !Refuse);
		}

		public void Poll()
		{
		}
	}
}
