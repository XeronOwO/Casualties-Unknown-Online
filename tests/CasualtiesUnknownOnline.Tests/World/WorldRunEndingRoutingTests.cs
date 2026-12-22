using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CasualtiesUnknownOnline.Runtime.Session.World.StoryParty;

namespace CasualtiesUnknownOnline.Tests.World;

[Trait("Category", "Integration")]
public sealed class WorldRunEndingRoutingTests
{
	[Fact]
	public void HostDecisionReplicatesTheStableMercRosterAndCarriesItAcrossTheSharedAdvance()
	{
		using var pair = ItemSimWorld.Create();
		pair.Host.Session.ReportSceneState(SceneStateType.InWorld, "Surface");
		pair.G1.Session.ReportSceneState(SceneStateType.InWorld, "Surface");
		pair.Driver.Tick(33);
		WorldGenerationReports.CommitRun(pair.Host, layerIndex: 10);
		WorldGenerationReports.CommitRun(pair.G1, layerIndex: 10);

		var host = pair.Host.Services.GetRequiredService<IWorldControl>();
		var guest = pair.G1.Services.GetRequiredService<IWorldControl>();
		var mercenaryPlayers = new[] { pair.G1.SteamId };
		Assert.Equal(RunEnding.Merc, host.DecideRunEnding(mercenaryPlayers));
		pair.Driver.Tick(33);
		Assert.Equal(mercenaryPlayers, host.MercenaryEndingPlayers);
		Assert.Equal(mercenaryPlayers, guest.MercenaryEndingPlayers);

		// A later inventory change cannot rewrite the already accepted identity set.
		Assert.Equal(RunEnding.Merc, host.DecideRunEnding([]));
		Assert.Equal(mercenaryPlayers, host.MercenaryEndingPlayers);

		var kernel = pair.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var current = kernel.QueryRun()!;
		Assert.True(kernel.TryAdvanceLayer(pair.Host.SteamId, current with { LayerIndex = 11, BiomeDepth = 11 }, out _, out _));
		pair.Driver.Tick(33);
		Assert.Equal(11, host.CurrentGeneration!.LayerIndex);
		Assert.Equal(mercenaryPlayers, host.MercenaryEndingPlayers);
		Assert.Equal(mercenaryPlayers, guest.MercenaryEndingPlayers);

		host.Story.Reset();
		guest.Story.Reset();
		host.Story.PrepareObservers(mercenaryPlayers);
		guest.Story.PrepareObservers(mercenaryPlayers);
		Assert.True(host.Story.HasDeparted(pair.G1.SteamId));
		Assert.True(guest.Story.HasDeparted(pair.G1.SteamId));
		var lab = new Progress(true, false, false, false, 0);
		host.Story.Update(lab, [pair.Host.SteamId, pair.G1.SteamId], mercenaryPlayers, 1f);
		guest.Story.Update(lab, [pair.Host.SteamId, pair.G1.SteamId], mercenaryPlayers, 1f);
		Assert.True(host.Story.HasDeparted(pair.G1.SteamId));
		Assert.True(guest.Story.HasDeparted(pair.G1.SteamId));
	}

	[Fact]
	public void SplitSurfaceRoutesRemainAtTheBarrierUntilBothPersonalStoriesFinish()
	{
		using var pair = ItemSimWorld.Create();
		pair.Host.Session.ReportSceneState(SceneStateType.InWorld, "Surface");
		pair.G1.Session.ReportSceneState(SceneStateType.InWorld, "Surface");
		pair.Driver.Tick(33);
		WorldGenerationReports.CommitRun(pair.Host, layerIndex: 10);
		WorldGenerationReports.CommitRun(pair.G1, layerIndex: 10);

		var hostWorld = pair.Host.Services.GetRequiredService<IWorldControl>();
		var guestWorld = pair.G1.Services.GetRequiredService<IWorldControl>();
		var mercenaryPlayers = new[] { pair.G1.SteamId };
		hostWorld.DecideRunEnding(mercenaryPlayers);
		pair.Driver.Tick(33);
		var living = new[] { pair.Host.SteamId, pair.G1.SteamId };
		var normal = new Progress(false, false, false, false, 0);
		var mercenary = normal with { Receipt = Progress.Merc };

		Assert.False(hostWorld.Story.Update(normal, living, mercenaryPlayers, 1f).PartyReady);
		guestWorld.Story.Update(normal, [], mercenaryPlayers, 1f);
		pair.Driver.Tick(33);

		var read = normal with { BreachRead = true };
		Assert.False(hostWorld.Story.Update(read, living, mercenaryPlayers, 2f).PartyReady);
		Assert.True(hostWorld.Story.WaitingForSurfaceParty);
		guestWorld.Story.Update(mercenary, [], mercenaryPlayers, 2f);
		pair.Driver.Tick(33);

		var ready = hostWorld.Story.Update(read, living, mercenaryPlayers, 3f);
		Assert.True(ready.PartyReady);
		Assert.False(hostWorld.Story.WaitingForSurfaceParty);
		pair.Driver.Tick(33);
		guestWorld.Story.Update(mercenary, [], mercenaryPlayers, 3f);
		Assert.False(guestWorld.Story.WaitingForSurfaceParty);
	}
}
