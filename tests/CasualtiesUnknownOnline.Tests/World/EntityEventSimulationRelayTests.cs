using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

/// <summary>
/// Phase-2 entity-event simulations: the relay topology (source-excluded relay to the other guests, host broadcast, the fluid channel and the spawn relay).
/// Split from EntityEventSimulationTests so xUnit v2 (serial inside a class) does
/// not serialize every hand-written simulation in one collection. The world and
/// the host-executor shell stay shared in EntityEventSimWorld.
/// </summary>
[Trait("Category", "Integration")]
public class EntityEventSimulationRelayTests
{
	[Fact]
	public void RefusedStateTransition_NeitherHostNorGuestReportReachesAnotherPlayer()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var world = w.Host.Services.GetRequiredService<IWorldControl>();
		const EntityEventKind kind = EntityEventKind.MedStationHealed;
		// A terminal phase makes the normal Triggered edge illegal. The preceding
		// consumption in the same composite must not leak into the checkpoint.
		Assert.True(kernel.TryExecuteCommand(new RecordTrapStateCommand(
			kernel.NextOperationId(), new ActorId(w.Host.SteamId), kernel.CurrentRunEpoch, AuthorityKind.HostOnly,
			new EntityPosition(10, 20), (int)kind, TrapPhase.Disabled, 0, 0), w.Host.SteamId, out _, out _));
		var revision = kernel.CurrentGlobalRevision;
		Assert.False(world.SendEntityEvent(new EntityEventMsg { Kind = kind, Position = new(10, 20) }));
		w.Trigger(w.G1, kind, 10, 20);

		Assert.Empty(w.G1Events);
		Assert.Empty(w.G2Events);
		Assert.Equal(0, w.HostExecutions.Value);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Empty(kernel.QueryWorldEntities()!.Consumptions);

		// A different station commits before its native host effect runs.
		ulong? appliedAt = null;
		w.HostExecuted += _ => appliedAt = kernel.CurrentGlobalRevision;
		w.Trigger(w.G1, kind, 11, 20);
		Assert.Equal(revision + 1, appliedAt);
		Assert.Equal(kind, Assert.Single(w.G2Events).Kind);
		Assert.Empty(w.G1Events);
	}

	[Fact]
	public void DuplicateDropId_StopsRelayAndPresentation_ButCannotUndoTheNativeObservation()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		Assert.True(kernel.TrySpawnCarried(w.G1.SteamId, 501, "rock", new(), out _, out _));
		var revision = kernel.CurrentGlobalRevision;
		var projected = new List<ulong>();
		w.Host.Services.GetRequiredService<IItemControl>().ItemSpawned += item => projected.Add(item.ItemId);

		Assert.True(guest.SendEntityEvent(BreakCrystal(10, 501)));
		Assert.Equal(1, w.HostExecutions.Value);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Empty(projected);
		Assert.Empty(w.HostPresentedDrops);
		Assert.Empty(w.G1Events);
		Assert.Empty(w.G2Events);

		Assert.True(guest.SendEntityEvent(BreakCrystal(11, 502)));
		Assert.Equal(2, w.HostExecutions.Value);
		Assert.Equal(revision + 1, kernel.CurrentGlobalRevision);
		Assert.Equal(502ul, Assert.Single(projected));
		Assert.Equal(502ul, Assert.Single(w.HostPresentedDrops).ItemId);
		Assert.Equal(502ul, Assert.Single(Assert.Single(w.G2Events).Drops).ItemId);
		Assert.Empty(w.G1Events);

		static EntityEventMsg BreakCrystal(float x, ulong id) => new()
		{
			Kind = EntityEventKind.CrystalFragileBroken,
			Position = new(x, 20),
			Drops = [new TrapDropEntryMsg { ItemId = id, Item = new CharacterItemMsg { ItemId = "rock", Condition = 1f }, Position = new(x, 20) }],
		};
	}

	[Fact]
	public void VisualOnly_BroadcastAndSourceExcludedRelayNeedNoKernelBatch()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var revision = kernel.CurrentGlobalRevision;
		const EntityEventKind kind = EntityEventKind.JumpPadLaunched;
		w.Trigger(w.Host, kind, 10, 20);
		w.Trigger(w.G1, kind, 11, 20);

		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Equal(1, w.HostExecutionsOf(kind));
		Assert.Equal(10f, Assert.Single(w.G1Events).Position.X);
		Assert.Collection(w.G2Events, first => Assert.Equal(10f, first.Position.X), second => Assert.Equal(11f, second.Position.X));
	}

	[Fact]
	public void GuestTrigger_RelayedToOtherGuest_SourceExcluded()
	{
		var w = EntityEventSimWorld.Create();
		w.Trigger(w.G1, EntityEventKind.MineExploded, 10f, 20f);

		Assert.True(w.G2Events.Count == 1,
			$"the other guest must get exactly one copy, got {w.G2Events.Count} (host executed {w.HostExecutions.Value} time(s))");
		Assert.True(w.G2Events[0].Kind == EntityEventKind.MineExploded, "the relay carries the event");
		Assert.True(w.G2Events[0].Position.X == 10f && w.G2Events[0].Position.Y == 20f, "the position key rides through");
		Assert.Empty(w.G1Events);
	}

	[Fact]
	public void HostTrigger_BroadcastToEveryGuest()
	{
		var w = EntityEventSimWorld.Create();
		w.Trigger(w.Host, EntityEventKind.SpikeStabbed, 5f, 5f);

		Assert.True(w.G1Events.Count == 1 && w.G2Events.Count == 1, $"both guests must get one copy (g1: {w.G1Events.Count}, g2: {w.G2Events.Count})");
	}

	[Fact]
	public void FluidInteraction_RelayedExcludingSource()
	{
		var w = EntityEventSimWorld.Create();
		var drinks = new List<FluidInteractionMsg>();
		w.G2.Services.GetRequiredService<IWorldControl>().FluidInteractionReceived += (_, msg) => drinks.Add(msg);

		w.G1.Services.GetRequiredService<IWorldControl>().SendFluidInteraction(new FluidInteractionMsg
		{
			Kind = FluidInteractionMsg.KindDrink,
			X = 2,
			Y = 3,
		});

		// The relay is the FluidInteractionHandler's own (source excluded).
		Assert.True(drinks.Count == 1, $"the other guest gets the drink, got {drinks.Count}");
		Assert.True(drinks[0].X == 2 && drinks[0].Y == 3, "the cell rides through");
	}

	[Fact]
	public void FluidPresentation_HostSendsToGuest_ReplaySurfaceFires()
	{
		var w = EntityEventSimWorld.Create();
		var presentations = new List<FluidPresentationMsg>();
		w.G1.Services.GetRequiredService<IWorldControl>().FluidPresentationReceived += msg => presentations.Add(msg);

		w.Host.Services.GetRequiredService<IWorldControl>().SendFluidPresentation(w.G1.SteamId, new FluidPresentationMsg
		{
			Kind = FluidPresentationMsg.KindWaterPush,
			X = 4,
			Y = 5,
			DirX = 1f,
			DirY = 0f,
		});

		Assert.True(presentations.Count == 1, $"the guest gets the fluid presentation, got {presentations.Count}");
		Assert.True(presentations[0].Kind == FluidPresentationMsg.KindWaterPush
			&& presentations[0].X == 4 && presentations[0].Y == 5
			&& presentations[0].DirX == 1f && presentations[0].DirY == 0f,
			"the push event rides through unchanged");
	}

	[Fact]
	public void EntitySpawned_DomainRelaysOnce_ToEveryMember()
	{
		var w = EntityEventSimWorld.Create();
		var g1Spawns = new List<EntitySpawnedMsg>();
		var g2Spawns = new List<EntitySpawnedMsg>();
		w.G1.Services.GetRequiredService<IWorldControl>().EntitySpawnedReceived += (_, msg) => g1Spawns.Add(msg);
		w.G2.Services.GetRequiredService<IWorldControl>().EntitySpawnedReceived += (_, msg) => g2Spawns.Add(msg);

		w.G1.Services.GetRequiredService<IWorldControl>().SendEntitySpawned(new EntitySpawnedMsg
		{
			Id = "caveticknest",
			Position = new NetVector2Msg(7f, 8f),
		});

		// The ADAPTER domain is the single relay owner (the handler never
		// broadcasts). The host's relay is a broadcast to every member — the
		// source included, whose copy makes the repeat a no-op.
		Assert.True(g1Spawns.Count == 1 && g2Spawns.Count == 1,
			$"every member must get exactly one relay (g1: {g1Spawns.Count}, g2: {g2Spawns.Count})");
	}
}
