using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Runtime.Session.World.StoryParty;

namespace CasualtiesUnknownOnline.Tests.World;

public sealed class StoryPartyTests
{
	[Fact]
	public void OnlyReadersWhoCanHoldTheTransitionAppearInItsCount()
	{
		var party = new StoryParty();
		var free = new Progress(true, true, false, false, 0);
		party.Report(1, free with { Receipt = Progress.Escape });
		party.Report(2, free);
		party.Report(3, free with { Unchipped = false, ThroughDoor = true });
		Assert.False(party.Decide(true, [1, 2, 3, 4, 5], [4]).PartyReady);
		Assert.Equal([1UL, 2UL, 5UL], party.Readers);
		Assert.Equal([2UL, 5UL], party.Pending);
		party.Report(2, free with { Receipt = Progress.Escape });
		Assert.True(party.Decide(true, [1, 2, 3, 4], [4]).PartyReady);
		Assert.Empty(party.Pending);
		Assert.Equal([1UL, 2UL], party.Readers);
		party.Reset();
		Assert.Empty(party.Readers);
	}

	[Fact]
	[Trait("Category", "Integration")]
	public void WaitingListTracksEachFinishEvenWhenTheBarrierIsStillClosed()
	{
		using var sim = ItemSimWorld.Create();
		foreach (var node in new[] { sim.Host, sim.G1, sim.G2 })
		{
			WorldGenerationReports.CommitRun(node, layerIndex: 10);
			node.Session.ReportSceneState(SceneStateType.InWorld, "Surface");
		}
		sim.Driver.Tick(33);
		var host = sim.Host.Services.GetRequiredService<IWorldControl>().Story;
		var guest = sim.G1.Services.GetRequiredService<IWorldControl>().Story;
		var other = sim.G2.Services.GetRequiredService<IWorldControl>().Story;
		ulong[] ids = [sim.Host.SteamId, sim.G1.SteamId, sim.G2.SteamId];
		var start = new Progress(false, false, false, false, 0);
		var read = start with { BreachRead = true };
		guest.Update(read, [], [], 1f);
		other.Update(start, [], [], 1f);
		sim.Driver.Tick(33);
		Assert.False(host.Update(start, ids, [], 1f).PartyReady);
		sim.Driver.Tick(33);
		Assert.Equal(ids, guest.Readers);
		Assert.Equal([ids[0], ids[2]], guest.Pending);
		Assert.False(host.Update(read, ids, [], 1.1f).PartyReady);
		sim.Driver.Tick(33);
		Assert.Equal([ids[2]], guest.Pending);
		guest.Receive(ids[2], new StoryDecisionMsg { Generation = WorldGenerationReports.StampOf(sim.G1) });
		guest.Receive(ids[0], new StoryDecisionMsg { Generation = WorldGenerationReports.StampOf(sim.G1, layerOverride: 9) });
		Assert.Equal([ids[2]], guest.Pending);
		var beforeRefresh = (host.Readers, host.Pending, GuestReaders: guest.Readers, GuestPending: guest.Pending);
		Assert.False(host.Update(read, ids, [], 4.3f).PartyReady);
		sim.Driver.Tick(33);
		Assert.Same(beforeRefresh.Readers, host.Readers);
		Assert.Same(beforeRefresh.Pending, host.Pending);
		Assert.Same(beforeRefresh.GuestReaders, guest.Readers);
		Assert.Same(beforeRefresh.GuestPending, guest.Pending);
		host.Forget(ids[2]);
		Assert.True(host.Update(read, [ids[0], ids[1]], [], 4.4f).PartyReady);
		sim.Driver.Tick(33);
		Assert.Empty(guest.Pending);
		Assert.Equal([ids[0], ids[1]], guest.Readers);
		guest.Reset();
		Assert.Empty(guest.Readers);
	}

	[Theory]
	[InlineData(true, false)]
	[InlineData(false, true)]
	[InlineData(false, false)]
	[InlineData(true, true)]
	public void SurfaceRoutesWaitForEachPlayersOwnStory(bool hostMerc, bool guestMerc)
	{
		var party = new StoryParty();
		var mercPlayers = new List<ulong>();
		if (hostMerc)
		{
			mercPlayers.Add(1);
		}
		if (guestMerc)
		{
			mercPlayers.Add(2);
		}
		var hostStart = new Progress(false, false, false, false, 0);
		var guestStart = hostStart;
		party.Report(1, hostStart);
		party.Report(2, guestStart);

		if (hostMerc || guestMerc)
		{
			Assert.False(party.Decide(false, [1, 2], mercPlayers).PartyReady);
		}

		if (hostMerc)
		{
			party.Report(1, hostStart with { Receipt = Progress.Merc });
		}
		else
		{
			party.Report(1, hostStart with { BreachRead = true });
		}
		Assert.False(party.Decide(false, [1, 2], mercPlayers).PartyReady);

		Assert.Equal([1UL, 2UL], party.Readers);
		Assert.Equal([2UL], party.Pending);
		if (guestMerc)
		{
			party.Report(2, guestStart with { Receipt = Progress.Merc });
		}
		else
		{
			party.Report(2, guestStart with { BreachRead = true });
		}

		var ready = party.Decide(false, [1, 2], mercPlayers);
		Assert.True(ready.PartyReady);
		Assert.True(ready.EveryoneFinished);
	}

	[Theory]
	[InlineData(1UL, 2UL)]
	[InlineData(2UL, 1UL)]
	public void MercenaryCanWatchOnlyDuringAnUnfinishedLabRoute(ulong observer, ulong teammate)
	{
		var party = new StoryParty();
		var surface = new Progress(false, false, false, false, Progress.Merc);
		party.Report(observer, surface);
		Assert.False(party.Decide(false, [observer, teammate], [observer]).AllowsReceiptSpectating(true, Progress.Merc, false));
		var play = new Progress(true, true, false, false, 0);
		party.Report(teammate, play);
		var active = party.Decide(true, [observer, teammate], [observer]);
		Assert.True(active.AllowsReceiptSpectating(true, 0, false));
		Assert.False(active.AllowsReceiptSpectating(false, 0, false));
		Assert.False(active.AllowsReceiptSpectating(false, Progress.Personal, true));
		Assert.True(active.AllowsReceiptSpectating(false, Progress.Personal, false));
		Assert.False(party.Decide(true, [observer], [observer]).AllowsReceiptSpectating(true, 0, false));
		Assert.False(party.Decide(true, [observer, teammate], [observer, teammate]).AllowsReceiptSpectating(true, 0, false));
		party.Report(teammate, play with { Receipt = Progress.Escape });
		var finished = party.Decide(true, [observer, teammate], [observer]);
		Assert.True(finished.EveryoneFinished);
		Assert.False(finished.AllowsReceiptSpectating(true, 0, false));
		Assert.False(finished.AllowsReceiptSpectating(false, Progress.Personal, false));
	}

	[Fact]
	public void SurfaceRouteMismatchCannotReleaseTheBarrier()
	{
		var party = new StoryParty();
		party.Report(1, new(false, false, false, true, 0));
		party.Report(2, new(false, false, false, true, 0));

		var decision = party.Decide(false, [1, 2], [2UL]);
		Assert.False(decision.RosterKnown);
		Assert.False(decision.PartyReady);
	}

	[Fact]
	public void BreachWaitsForEveryLivingReaderRegardlessOfOrderOrDeparture()
	{
		var party = new StoryParty();
		party.Report(1, new(false, false, false, true, 0));
		Assert.False(party.Decide(false, [1, 2]).PartyReady);
		party.Report(2, default);
		Assert.False(party.Decide(false, [1, 2]).PartyReady);
		Assert.True(party.Decide(false, [1]).PartyReady);
		party.Report(2, new(false, false, false, true, 0));
		Assert.True(party.Decide(false, [1, 2]).PartyReady);
		party.Forget(2);
		Assert.False(party.Decide(false, [1, 2]).RosterKnown);
		party.Reset();
		Assert.False(party.Decide(false, [1]).PartyReady);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void UniformPartiesDoNotSplitAndBothNeedTheirOwnReceipt(bool unchipped)
	{
		var party = new StoryParty();
		var start = new Progress(true, unchipped, false, false, 0);
		var finish = start with { Receipt = unchipped ? Progress.Escape : Progress.Biopod };
		party.Report(1, start);
		party.Report(2, start);
		var initial = party.Decide(true, [1, 2]);
		Assert.False(initial.Mixed);
		Assert.False(initial.Escaping);
		party.Report(2, finish);
		Assert.False(party.Decide(true, [1, 2]).PartyReady);
		party.Report(1, finish);
		Assert.True(party.Decide(true, [1, 2]).EveryoneFinished);
	}

	[Fact]
	public void MixedPartyCountsOnlyEscapingReadersButKeepsTheHostUntilAllBranchesFinish()
	{
		var party = new StoryParty();
		var chipped = new Progress(true, false, false, false, 0);
		var escaping = new Progress(true, true, true, false, 0);
		party.Report(1, chipped);
		party.Report(2, escaping);
		party.Report(3, escaping with { Escaping = false });
		var active = party.Decide(true, [1, 2, 3]);
		Assert.True(active.Mixed);
		Assert.False(active.Escaping);
		party.Report(1, chipped with { ThroughDoor = true });
		Assert.False(party.Decide(true, [1, 2, 3]).Escaping);
		party.Report(2, escaping);
		Assert.True(party.Decide(true, [1, 2, 3]).Escaping);
		party.Report(2, escaping with { Receipt = Progress.Escape });
		Assert.False(party.Decide(true, [1, 2, 3]).PartyReady);
		var parted = party.Decide(true, [1, 2]);
		Assert.True(parted.PartyReady);
		Assert.False(parted.EveryoneFinished);
		party.Report(1, chipped with { ThroughDoor = true, Receipt = Progress.Biopod });
		Assert.True(party.Decide(true, [1, 2]).EveryoneFinished);
		Assert.True(party.Decide(true, [1]).Mixed);
		party.Reset();
		party.Report(1, chipped);
		Assert.False(party.Decide(true, [1]).Mixed);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void LastDoorOrDisconnectReleasesAttackBeforeAnyReceipt(bool disconnect)
	{
		var party = new StoryParty();
		var chipped = new Progress(true, false, false, false, 0);
		var left = chipped with { ThroughDoor = true };
		var armed = chipped with { Unchipped = true };
		party.Report(1, chipped);
		party.Report(2, armed);
		Assert.False(party.Decide(true, [1, 2, 3]).AttacksOpen);
		party.Report(3, chipped);
		party.Report(1, left);
		party.Report(2, armed with { Escaping = true });
		Assert.False(party.Decide(true, [1, 2, 3]).AttacksOpen);
		Assert.Equal([1UL], party.Departed);
		party.Report(1, chipped); // a late pre-door update
		if (disconnect)
		{
			party.Forget(3);
		}
		else
		{
			party.Report(3, left);
		}

		ulong[] living = disconnect ? [1, 2] : [1, 2, 3];
		var ready = party.Decide(true, living);
		Assert.True(ready.AttacksOpen);
		Assert.False(ready.Escaping);
		Assert.False(ready.EveryoneFinished);
		party.Report(2, armed with { Escaping = true });
		Assert.True(party.Decide(true, living).Escaping);
		party.Reset();
		Assert.Empty(party.Departed);
	}

	[Theory]
	[InlineData(true, true, true, false, false)]
	[InlineData(true, true, true, true, true)]
	[InlineData(true, true, false, true, false)]
	[InlineData(true, false, true, true, false)]
	[InlineData(false, true, true, false, true)]
	[InlineData(false, false, false, true, false)]
	public void LabInputKeepsTheNativeUniformRouteAndWaitsForMixedDialogue(
		bool mixed, bool open, bool unchipped, bool finished, bool expected)
	{
		var result = new Decision(true, mixed, false, false, false, true, open);
		Assert.Equal(expected, result.AllowsLabAttack(unchipped, finished));
		Assert.False((result with { RosterKnown = false }).AllowsLabAttack(unchipped, finished));
		Assert.False((result with { InLab = false }).AllowsLabAttack(unchipped, finished));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void AChangedChipOrNewArrivalCannotQueueAnEarlyHit(bool wasAlreadyPresent)
	{
		var party = new StoryParty();
		var free = new Progress(true, true, false, false, 0);
		var chipped = free with { Unchipped = false };
		party.Report(1, free);
		if (wasAlreadyPresent)
		{
			party.Report(2, free);
		}

		Assert.True(party.Decide(true, wasAlreadyPresent ? [1UL, 2UL] : [1UL]).AttacksOpen);
		// Two reports can arrive before the host's next decision.
		party.Report(2, chipped);
		party.Report(1, free with { Escaping = true });
		var locked = party.Decide(true, [1, 2]);
		Assert.True(locked.Mixed);
		Assert.False(locked.AttacksOpen);
		Assert.False(locked.Escaping);
		party.Report(2, chipped with { ThroughDoor = true });
		var opened = party.Decide(true, [1, 2]);
		Assert.True(opened.AttacksOpen);
		Assert.False(opened.Escaping);
		party.Report(1, free with { Escaping = true });
		Assert.True(party.Decide(true, [1, 2]).Escaping);
	}

	[Fact]
	public void DelayedProgressCannotReopenACompletedEndingOrUndoReading()
	{
		var party = new StoryParty();
		var lab = new Progress(true, false, false, false, 0);
		party.Report(1, lab with { Receipt = Progress.Biopod });
		party.Report(1, lab);
		party.Report(2, lab with { Receipt = Progress.Biopod });
		Assert.True(party.Decide(true, [1, 2]).EveryoneFinished);

		party.Reset();
		var read = new Progress(false, false, false, true, 0);
		party.Report(1, read);
		party.Report(1, default);
		party.Report(2, read);
		Assert.True(party.Decide(false, [1, 2]).PartyReady);

		party.Forget(1);
		party.Report(1, default);
		Assert.False(party.Decide(false, [1, 2]).PartyReady);
	}

	[Fact]
	public void InvalidCombinationsAndWrongScenesDoNotCount()
	{
		var party = new StoryParty();
		party.Report(1, new(false, true, true, true, 0));
		Assert.False(party.Decide(false, [1]).RosterKnown);
		party.Report(1, new(true, true, true, false, 3));
		Assert.False(party.Decide(true, [1]).RosterKnown);
		party.Report(1, new(true, true, false, false, 0, true));
		Assert.False(party.Decide(true, [1]).RosterKnown);
		party.Report(1, new(true, true, false, false, 0));
		Assert.False(party.Decide(false, [1]).RosterKnown);
	}

	[Fact]
	[Trait("Category", "Integration")]
	public void LeavingAndRetryingTheLabDoesNotReuseAReceiptOrHideTheReturningPlayer()
	{
		using var pair = ItemSimWorld.Create();
		WorldGenerationReports.CommitRun(pair.Host, layerIndex: 11);
		WorldGenerationReports.CommitRun(pair.G1, layerIndex: 11);
		pair.Host.Session.ReportSceneState(SceneStateType.InWorld, "Lab");
		pair.G1.Session.ReportSceneState(SceneStateType.InWorld, "Lab");
		pair.Driver.Tick(33);
		var host = pair.Host.Services.GetRequiredService<IWorldControl>();
		var guest = pair.G1.Services.GetRequiredService<IWorldControl>();
		ulong[] both = [pair.Host.SteamId, pair.G1.SteamId];
		var start = new Progress(true, false, false, false, 0);
		var read = start with { Receipt = Progress.Biopod };
		guest.Story.Update(start, [], [], 1f);
		pair.Driver.Tick(33);
		Assert.False(host.Story.Update(read, both, [], 1f).PartyReady);
		host.Story.Forget(both[1]);
		Assert.True(host.Story.Update(read, [both[0]], [], 2f).EveryoneFinished);
		Assert.True(host.Story.HasDeparted(both[0]));
		pair.Driver.Tick(33);
		Assert.True(guest.Story.HasDeparted(both[0]));

		var previous = WorldGenerationReports.StampOf(pair.Host);
		host.PublishRunEnded(0);
		Assert.False(host.Story.HasDeparted(both[0]));
		pair.Driver.Tick(33);
		Assert.False(guest.Story.HasDeparted(both[0]));

		WorldGenerationReports.CommitRun(pair.Host, layerIndex: 11);
		host.Story.Receive(both[1], new StoryProgressMsg
		{
			Generation = previous,
			InLab = true,
			Receipt = Progress.Biopod,
		});
		Assert.False(host.Story.Update(start, both, [], 3f).RosterKnown);
		host.Story.Receive(both[1], new StoryProgressMsg
		{
			Generation = WorldGenerationReports.StampOf(pair.Host),
			InLab = true,
			Receipt = Progress.Biopod,
		});
		var waiting = host.Story.Update(start, both, [], 4f);
		Assert.True(waiting.RosterKnown);
		Assert.False(waiting.PartyReady);
		Assert.True(host.Story.Update(read, both, [], 5f).EveryoneFinished);
	}

	[Fact]
	[Trait("Category", "Integration")]
	public void OnlyCurrentReportsAndTheHostsDecisionCrossTheWire()
	{
		using var pair = ItemSimWorld.Create();
		WorldGenerationReports.CommitRun(pair.Host, layerIndex: 11);
		WorldGenerationReports.CommitRun(pair.G1, layerIndex: 11);
		pair.Host.Session.ReportSceneState(SceneStateType.InWorld, "Lab");
		pair.G1.Session.ReportSceneState(SceneStateType.InWorld, "Lab");
		pair.Driver.Tick(33);
		var host = pair.Host.Services.GetRequiredService<IWorldControl>().Story;
		var guest = pair.G1.Services.GetRequiredService<IWorldControl>().Story;
		ulong[] ids = [pair.Host.SteamId, pair.G1.SteamId];
		var inLab = new Progress(true, false, false, false, 0);
		var sender = pair.G1.Services.GetRequiredService<PacketSender>();
		sender.Send(pair.Host.SteamId, NetMsg.StoryProgress, new StoryProgressMsg
		{
			Generation = WorldGenerationReports.StampOf(pair.Host, layerOverride: 10),
			InLab = true,
			Escaping = true,
		});
		pair.Driver.Tick(33);
		Assert.False(host.Update(inLab, ids, [], 1f).RosterKnown);
		var other = inLab with { Unchipped = true };
		guest.Update(other, [], [], 1f);
		pair.Driver.Tick(33);
		var before = host.Update(inLab, ids, [], 2f);
		Assert.True(before.Mixed);
		Assert.False(before.Escaping);
		pair.Driver.Tick(33);
		guest.Receive(pair.G2.SteamId, new StoryDecisionMsg { InLab = true, Escaping = true, Generation = WorldGenerationReports.StampOf(pair.G1) });
		Assert.Equal(before, guest.Update(other, [], [], 2f));
		guest.Update(other with { Escaping = true }, [], [], 2.1f);
		pair.Driver.Tick(33);
		Assert.False(host.Update(inLab, ids, [], 2.2f).Escaping);
		var left = inLab with { ThroughDoor = true };
		var open = host.Update(left, ids, [], 2.3f);
		Assert.True(open.AttacksOpen);
		Assert.False(open.Escaping);
		pair.Driver.Tick(33);
		Assert.Equal(open, guest.Update(other, [], [], 2.4f));
		Assert.True(guest.HasDeparted(ids[0]));
		guest.Update(other with { Escaping = true }, [], [], 2.5f);
		pair.Driver.Tick(33);
		Assert.True(host.Update(left, ids, [], 2.6f).Escaping);
	}
}
