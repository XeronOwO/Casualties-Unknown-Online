using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// The speech channel (the Talker domain — the bubble text is DATA: the final
/// string, the receiver only displays it): a player's bubble reports
/// guest → host and relays source-excluded (its own bubble is local); a
/// trader's bubble is host-broadcast to every member (the host's trader is
/// authoritative). The GameAdapter side (TalkPatch suppression + the clone
/// replay) is the phase-B runtime verification.
/// </summary>
[Trait("Category", "Integration")]
public class SpeechChannelTests
{
	[Fact]
	public void EarlierVisitIsRefusedOnReportAndBroadcast()
	{
		var w = EntityEventSimWorld.Create();
		var host = w.Host.Services.GetRequiredService<IWorldControl>();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		host.SpeechReceived += (_, _) => Assert.Fail("An old line reached the host.");
		guest.SpeechReceived += (_, _) => Assert.Fail("An old line reached a member.");
		var line = new SpeechMsg { SpeakerSteamId = w.G1.SteamId, Generation = guest.CurrentGeneration, Text = "earlier" };
		host.PublishWorldParams(new WorldStartParams { BiomeDepth = 9, RandomState = [1, 2, 3, 4] });
		Assert.NotEqual(line.Generation!.LayerIndex, host.CurrentGeneration!.LayerIndex);
		guest.SendSpeech(line);
		host.BroadcastSpeech(0, line);
	}

	[Fact]
	public void SpeakersArrivingLateGetOnlyTheirCurrentLineAtItsOriginalAge()
	{
		var bubbles = new PendingPlayerSpeech();
		var visit = new WorldReportGeneration(1, 2);
		bubbles.Report(10, visit, "old", 0);
		bubbles.Update(visit, 5, (_, _, _) => false);
		bubbles.Report(10, visit, "new", 10);
		bubbles.Report(20, visit, "left", 50);
		bubbles.Remove(20);
		bubbles.Report(30, new(1, 1), "previous", 0);
		bubbles.Report(40, visit, "short", 0);
		bubbles.Report(50, visit, "123456789012345678", 0);
		var seen = new List<(ulong, string, float)>();
		bubbles.Update(visit, 1160, (peer, text, age) =>
		{
			if (peer != 10)
			{
				return false;
			}
			seen.Add((peer, text, age));
			return true;
		});
		Assert.Equal((10UL, "new", 1.15f), Assert.Single(seen));
		bubbles.Update(visit, 3500, (peer, text, age) =>
		{
			seen.Add((peer, text, age));
			return true;
		});
		Assert.Equal(2, seen.Count);
		Assert.Equal((50UL, "123456789012345678", 3.5f), seen[1]);
		Assert.False(bubbles.HasPending);
		bubbles.Report(50, visit, "same map, new visit", 3500);
		bubbles.Update(new(1, 3), 3501, (_, _, _) => throw new InvalidOperationException());
		Assert.False(bubbles.HasPending);
	}

	[Fact]
	public void PlayerBubble_RelaysExcludingSource()
	{
		var w = EntityEventSimWorld.Create();
		var hostBubbles = new List<SpeechMsg>();
		var g2Bubbles = new List<SpeechMsg>();
		var g1Bubbles = new List<SpeechMsg>();
		w.Host.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => hostBubbles.Add(msg);
		w.G1.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => g1Bubbles.Add(msg);
		w.G2.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => g2Bubbles.Add(msg);

		w.G1.Services.GetRequiredService<IWorldControl>().SendSpeech(new SpeechMsg { SpeakerSteamId = w.G1.SteamId, Text = "hi there" });

		Assert.True(hostBubbles.Count == 1, $"the host must receive the report, got {hostBubbles.Count}");
		Assert.True(hostBubbles[0].Text == "hi there", "the final string rides through");
		Assert.True(g2Bubbles.Count == 1, $"the other guest must get the relay, got {g2Bubbles.Count}");
		Assert.True(g2Bubbles[0].SpeakerSteamId == w.G1.SteamId, "the speaker key rides through");
		Assert.Empty(g1Bubbles); // source excluded — its own bubble is local
	}

	[Fact]
	public void PlayerBubbleClaimingAnotherSpeaker_IsDroppedAtTheHost()
	{
		// The speaker key is a CLAIM: the bubble is replayed on the clone of the
		// member the payload names, so a report naming somebody else's mouth is the
		// same spoof a chat line claiming another author already has refused. The
		// bubble is presentation and nothing durable rides it, so the host drops it
		// and answers nothing — the named member's own client speaks for itself.
		var w = EntityEventSimWorld.Create();
		var hostBubbles = new List<SpeechMsg>();
		var g2Bubbles = new List<SpeechMsg>();
		w.Host.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => hostBubbles.Add(msg);
		w.G2.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => g2Bubbles.Add(msg);

		w.G1.Services.GetRequiredService<IWorldControl>().SendSpeech(new SpeechMsg { SpeakerSteamId = w.G2.SteamId, Text = "not mine" });

		Assert.Empty(hostBubbles);
		Assert.Empty(g2Bubbles);
	}

	[Fact]
	public void TraderBubble_BroadcastsToEveryMember()
	{
		var w = EntityEventSimWorld.Create();
		var g1Bubbles = new List<SpeechMsg>();
		var g2Bubbles = new List<SpeechMsg>();
		w.G1.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => g1Bubbles.Add(msg);
		w.G2.Services.GetRequiredService<IWorldControl>().SpeechReceived += (_, msg) => g2Bubbles.Add(msg);

		w.Host.Services.GetRequiredService<IWorldControl>().BroadcastSpeech(0, new SpeechMsg
		{
			SpeakerSteamId = 0,
			TraderPosition = new NetVector2Msg(5f, 6f),
			Text = "trade talk",
		});

		Assert.True(g1Bubbles.Count == 1 && g2Bubbles.Count == 1,
			$"every member gets the trader bubble (g1: {g1Bubbles.Count}, g2: {g2Bubbles.Count})");
		Assert.True(g1Bubbles[0].TraderPosition!.X == 5f && g1Bubbles[0].TraderPosition!.Y == 6f, "the trader position key rides through");
		Assert.True(g1Bubbles[0].Text == "trade talk", "the final string rides through");
	}
}
