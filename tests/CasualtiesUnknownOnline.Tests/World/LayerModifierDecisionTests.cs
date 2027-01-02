using System;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Status = CasualtiesUnknownOnline.Runtime.Session.World.LayerModifierDecision.Status;

namespace CasualtiesUnknownOnline.Tests.World;

public class LayerModifierDecisionTests
{
	private static IWorldControl World(TestNode node) => node.Services.GetRequiredService<IWorldControl>();
	private static WorldStartParams Start(byte depth = 0, byte scene = 0) => new() { RandomState = [1, 2, 3], BiomeDepth = depth, BiomeOverride = scene };
	private static LayerModifierDraw Draw(int index) => new(index, [4, 5, 6]);

	[Theory]
	[InlineData(-1)]
	[InlineData(0)]
	[InlineData(3)]
	public void EmptyLayer_FastGuestWaitsAndBothGuestsUseTheCommittedContinuation(int index)
	{
		using var w = ItemSimWorld.Create();
		var world = World(w.Host);
		world.PublishWorldParams(Start());
		w.Driver.Tick(50);
		var guest = World(w.G1).Decisions.BeginGeneration();
		Assert.Equal(Status.Waiting, guest.Poll());
		Assert.Throws<InvalidOperationException>(() => guest.Resolve(Draw(2)));
		var host = world.Decisions.BeginGeneration();
		Assert.Equal(Status.Ready, host.Poll());
		Assert.Equal(index, host.Resolve(Draw(index)).Index);
		w.Driver.TickUntil(() => guest.Poll() == Status.Ready, 1_000);
		var slow = World(w.G2).Decisions.BeginGeneration();
		foreach (var decision in new[] { guest, slow, world.Decisions.BeginGeneration() })
		{
			Assert.Equal(Status.Ready, decision.Poll());
			var resolved = decision.Resolve(new LayerModifierDraw(2, [9, 8, 7]));
			Assert.Equal(index, resolved.Index);
			Assert.Equal([4, 5, 6], resolved.InitializationState);
		}
		Assert.Null(world.Decisions.CommitDraw(world.Decisions.Generation!.Value, Draw(2)));
		world.PublishWorldParams(Start(1));
		w.Driver.Tick(50);
		Assert.Null(world.Decisions.Run!.Modifier);
		Assert.Equal(Status.Aborted, guest.Poll());
		Assert.Throws<InvalidOperationException>(() => guest.Resolve(Draw(1)));
		Assert.Equal(Status.Waiting, World(w.G1).Decisions.BeginGeneration().Poll());
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void DryReplaysTheGeneratingHostsDecisionDespiteDifferentLocalCharacters(bool preserve)
	{
		using var w = ItemSimWorld.Create();
		var world = World(w.Host);
		world.PublishWorldParams(Start());
		w.Driver.Tick(50);
		var guest = World(w.G1).Decisions.BeginGeneration();
		var local = Draw(LayerModifierDraw.Dry) with { PreserveDryLiquids = !preserve };
		var original = Draw(LayerModifierDraw.Dry) with { PreserveDryLiquids = preserve };
		world.Decisions.BeginGeneration().Resolve(original);
		w.Driver.TickUntil(() => guest.Poll() == Status.Ready, 1_000);
		Assert.Equal(preserve, guest.Resolve(local).PreserveDryLiquids);
		var late = World(w.G2).Decisions.BeginGeneration();
		Assert.Equal(Status.Ready, late.Poll());
		Assert.Equal(preserve, late.Resolve(local).PreserveDryLiquids);
		var replay = world.Decisions.BeginGeneration();
		Assert.Equal(Status.Ready, replay.Poll());
		Assert.Equal(preserve, replay.Resolve(local).PreserveDryLiquids);
	}

	[Theory]
	[InlineData(9, 0)]
	[InlineData(11, 0)]
	[InlineData(0, 1)]
	public void NoNativeRoll_SkipsTheBarrierAndRejectsFabricatedDraws(byte depth, byte scene)
	{
		using var w = ItemSimWorld.Create();
		var world = World(w.Host);
		world.PublishWorldParams(Start(depth, scene));
		w.Driver.Tick(50);
		Assert.Equal(Status.Ready, World(w.G1).Decisions.BeginGeneration().Poll());
		Assert.Null(world.Decisions.CommitDraw(world.Decisions.Generation!.Value, Draw(-1)));
	}

	[Fact]
	public void AnUnresolvedDraw_TimesOutWithoutExecutingALocalEffect()
	{
		using var w = ItemSimWorld.Create();
		World(w.Host).PublishWorldParams(Start(10));
		w.Driver.Tick(50);
		var gate = World(w.G1).Decisions.BeginGeneration();
		Assert.Equal(Status.Waiting, gate.Poll());
		w.G1.Clock.Advance(5_000);
		Assert.Equal(Status.Waiting, gate.Poll());
		w.G1.Clock.Advance(55_000);
		Assert.Equal(Status.Aborted, gate.Poll());
		Assert.Null(gate.Recorded);
	}

	[Fact]
	public void GuestDisconnect_CancelsItsGenerationBarrierWithoutTreatingTheExitAsAnOnlineFailure()
	{
		using var w = ItemSimWorld.Create();
		var world = World(w.Host);
		world.PublishWorldParams(Start());
		w.Driver.Tick(50);
		var decision = World(w.G1).Decisions.BeginGeneration();
		Assert.Equal(Status.Waiting, decision.Poll());

		w.G1.Session.EndSession();

		Assert.Equal(Status.Cancelled, decision.Poll());
	}

	[Fact]
	public void Scanner_RequiresTheActualItemAndCommitsOnceAcrossBothMembers()
	{
		using var w = ItemSimWorld.Create();
		var world = World(w.Host);
		world.PublishWorldParams(Start());
		world.Decisions.BeginGeneration().Resolve(Draw(0));
		var generation = world.Decisions.Generation!.Value;
		var owner = new ActorId(w.G1.SteamId);
		Assert.True(w.StageKernelRow(owner.Value, 41, "nanotechscanner", ItemLocation.Carried(owner), new CharacterItemMsg { ItemId = "nanotechscanner" }));
		Assert.True(w.StageKernelRow(owner.Value, 42, "rock", ItemLocation.Carried(owner), new CharacterItemMsg { ItemId = "rock" }));
		Assert.True(w.StageKernelRow(w.Host.SteamId, 43, "nanotechscanner", ItemLocation.World(1, 2), new CharacterItemMsg { ItemId = "nanotechscanner" }));
		w.Driver.Tick(50);
		var one = World(w.G1).Decisions;
		var two = World(w.G2).Decisions;
		var refusals = 0;
		one.CommandRejected += (kind, _, _) => refusals += kind == WireCommandKind.ActivateMercenaryRun ? 1 : 0;
		two.CommandRejected += (kind, _, _) => refusals += kind == WireCommandKind.ActivateMercenaryRun ? 1 : 0;
		Assert.False(two.ActivateMercenary(generation, 0));
		Assert.True(two.ActivateMercenary(generation, 41));
		Assert.True(one.ActivateMercenary(generation, 42));
		w.Driver.TickUntil(() => refusals == 2, 1_000);
		Assert.False(world.Decisions.Run!.MercenaryActive);
		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { DelayMs = 50 });
		w.Driver.Network.SetFaults(w.G2.SteamId, w.Host.SteamId, new LinkFaults { DelayMs = 75 });
		Assert.True(one.ActivateMercenary(generation, 41));
		Assert.True(two.ActivateMercenary(generation, 43));
		w.Driver.TickUntil(() => refusals == 3 && one.Run?.MercenaryActive == true && two.Run?.MercenaryActive == true, 1_000);
		var winner = world.Decisions.Run!.MercenaryActivator;
		Assert.Equal(owner.Value, winner);
		Assert.Equal(winner, one.Run!.MercenaryActivator);
		Assert.Equal(winner, two.Run!.MercenaryActivator);
		Assert.False(world.WorldParams!.IsMercRun);
		Assert.Equal(0, one.Run.Modifier!.Index);
		Assert.Equal(ItemLocation.Carried(owner), w.KernelRow(41)!.Value.Location);
		Assert.Equal(ItemLocationKind.World, w.KernelRow(43)!.Value.Location.Kind);
		world.PublishWorldParams(Start(1));
		w.Driver.Tick(50);
		Assert.True(two.Run!.IsMercRun);
		Assert.Null(one.Run!.MercenaryActivator);
		Assert.Null(one.Run.Modifier);
		Assert.False(one.ActivateMercenary(generation, 41));
	}

	[Fact]
	public void Handshake_CarriesTheLiveRouteWithoutChangingTheLayerBeingRegenerated()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		using (host)
		using (guest)
		{
			host.Steam.FireLobbyCreated(9001);
			host.Steam.LobbyMembers = [host.SteamId, guest.SteamId];
			var world = World(host);
			world.PublishWorldParams(Start());
			world.Decisions.BeginGeneration().Resolve(Draw(-1));
			var kernel = host.Services.GetRequiredService<ItemKernelAuthority>();
			Assert.True(kernel.TrySpawnCarried(host.SteamId, 101, "nanotechscanner", new CharacterItemMsg { ItemId = "nanotechscanner" }, out _, out _));
			Assert.True(world.Decisions.ActivateMercenary(world.Decisions.Generation!.Value, 101));
			guest.Steam.FireLobbyEntered(9001);
			var received = World(guest);
			Assert.False(received.WorldParams!.IsMercRun);
			Assert.Equal(host.SteamId, received.Decisions.Run!.MercenaryActivator);
			var draw = received.Decisions.BeginGeneration();
			Assert.Equal(Status.Ready, draw.Poll());
			Assert.Equal(-1, draw.Resolve(Draw(1)).Index);
			host.Session.EndSession();
			Assert.Null(world.Decisions.Run);
		}
	}

	[Fact]
	public void MalformedDraw_IsNeverInterpretedAsAMiss()
	{
		Assert.Throws<InvalidOperationException>(() => KernelDomainWireMapper.FromWireRun(new WireRunState { PreserveDryLiquids = true }));
		Assert.Throws<InvalidOperationException>(() => KernelDomainWireMapper.FromWireRun(new WireRunState
		{
			ModifierIndex = 0,
			ModifierInitializationState = [1, 2, 3],
			PreserveDryLiquids = true,
		}));
		Assert.Throws<InvalidOperationException>(() => KernelDomainWireMapper.FromWireRun(new WireRunState { ModifierIndex = -1 }));
		Assert.Throws<InvalidOperationException>(() => KernelDomainWireMapper.FromWireRun(new WireRunState { ModifierInitializationState = [1] }));
		using var w = ItemSimWorld.Create();
		var world = World(w.Host);
		world.PublishWorldParams(Start());
		var generation = world.Decisions.Generation!.Value;
		Assert.Null(world.Decisions.CommitDraw(generation, Draw(-2)));
		Assert.Null(world.Decisions.CommitDraw(generation, Draw(0) with { PreserveDryLiquids = true }));
		Assert.Null(world.Decisions.CommitDraw(generation, new LayerModifierDraw(-1, [1])));
		Assert.Null(world.Decisions.Run!.Modifier);
	}
}
