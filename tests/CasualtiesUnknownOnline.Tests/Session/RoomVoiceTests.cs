using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Voice;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.Session;

public sealed class RoomVoiceTests
{
	private static VoiceChannel Audio(TestNode node) => node.Services.GetRequiredService<VoiceChannel>();

	[Fact]
	public void LobbySpeechInBothDirectionsIsLossTolerantAndNeverEchoed()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(11, 22, 33);
		var here = new List<VoiceFrameMsg>();
		var there = new List<VoiceFrameMsg>();
		Audio(host).Received += here.Add;
		Audio(guest).Received += there.Add;
		Assert.False(host.Session.LocalInWorld);
		Audio(guest).Begin();
		Audio(guest).Send([1]);
		Assert.Equal(22UL, Assert.Single(here).Speaker);
		Assert.Empty(there);
		network.SetFaults(11, 22, new LinkFaults { UnreliableDropRate = 1 });
		network.SetFaults(22, 11, new LinkFaults { UnreliableDropRate = 1 });
		Audio(host).Begin();
		Audio(host).Send([2]);
		Audio(guest).Send([3]);
		Assert.Empty(there);
		Assert.Single(here);
		network.SetFaults(11, 22, new LinkFaults { Duplicate = true });
		Audio(host).Send([4]);
		Assert.Equal(11UL, Assert.Single(there).Speaker);
		Assert.Equal(1U, there[0].Number);
		Assert.Single(here);
	}

	[Fact]
	public void MutingAnAuthorIsLocalToTheListenerAndDoesNotStopTheRelay()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(11, 22, 33);
		host.Steam.LobbyMembers = [11, 22, 44];
		var third = TestNode.Create(44, network,
			new FakeSteamService(44) { LobbyOwner = 11, LobbyMembers = [11, 22, 44] }, host.Clock, pumpFirstFrame: true);
		third.Steam.FireLobbyEntered(33);
		Assert.True(Audio(third).Members.ContainsKey(22));
		Assert.True(Audio(guest).Members.ContainsKey(44));
		var here = new List<VoiceFrameMsg>();
		var there = new List<VoiceFrameMsg>();
		Audio(host).Received += here.Add;
		Audio(third).Received += there.Add;
		Audio(host).SetLevel(22, 0);
		Audio(guest).Begin();
		Audio(guest).Send([7]);
		Assert.Empty(here);
		Assert.Equal(22UL, Assert.Single(there).Speaker);
		Assert.Equal(1, Audio(third).Level(22));
		Audio(host).SetLevel(22, 0.25f);
		Audio(host).SetLevel(22, float.NaN);
		Assert.Equal(0.25f, Audio(host).Level(22));
		network.SetFaults(11, 44, new LinkFaults { UnreliableDropRate = 1 });
		Audio(guest).Send([8]);
		Assert.Single(here);
		Assert.Single(there);
		host.Session.RemoveMember(22, "disconnect");
		Assert.False(Audio(third).Members.ContainsKey(22));
		host.Session.EndSession();
		Assert.Equal(1, Audio(host).Level(22));
	}

	[Fact]
	public void RefusesSpoofedOversizedAndRetiredPacketsEvenWhenTheSameMemberRejoins()
	{
		var (host, guest, network) = TestNode.CreatePairWithNetwork(11, 22, 33);
		var messages = new List<VoiceFrameMsg>();
		Audio(host).Received += messages.Add;
		var link = guest.Session.Members.Single().VoiceLink;
		Assert.NotEqual(0UL, link);
		var frame = new VoiceFrameMsg { Speaker = 44, Link = link, Stream = 7, Audio = [2] };
		void Send() => network.Deliver(22, 11, NetPacket.Encode(NetMsg.VoiceFrame, frame));
		Send();
		frame.Speaker = 22;
		frame.Audio = new byte[VoiceChannel.MaxBytes + 1];
		Send();
		frame.Audio = new byte[400];
		Send();
		frame.Audio = [];
		Send();
		frame.Audio = [1];
		frame.Link = 0;
		Send();
		Assert.Empty(messages);
		frame.Link = link;
		Send();
		Assert.Single(messages);
		guest.Session.EndSession();
		guest.Steam.FireLobbyEntered(33);
		Assert.NotEqual(link, guest.Session.Members.Single().VoiceLink);
		frame.Number++;
		Send();
		Assert.Single(messages);
		Audio(guest).Begin();
		Audio(guest).Send([7]);
		Assert.Equal(2, messages.Count);
	}

	[Fact]
	public void WindowAcceptsShortReorderingOnceAndSharesAFloodBudgetAcrossPresses()
	{
		var window = new VoiceWindow(1);
		Assert.True(window.Accept(5, 22, 0, out var start) && start);
		Assert.True(window.Accept(5, 21, 0, out start) && !start);
		Assert.False(window.Accept(5, 21, 0, out _));
		Assert.False(window.Accept(5, 14, 0, out _));
		Assert.False(window.Accept(4, 23, 0, out _));
		var count = Enumerable.Range(6, 100).Count(i => window.Accept((ulong)i, 0, 0, out _));
		Assert.InRange(count, 1, 12);
		Assert.True(window.Accept(120, 0, 40, out _));
	}
}
