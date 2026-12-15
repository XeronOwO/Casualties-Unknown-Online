using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Fakes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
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
		const EntityEventKind kind = EntityEventKind.BioTerminalUnlocked;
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

		// A different terminal commits before its native host effect runs.
		ulong? appliedAt = null;
		w.HostExecuted += _ => appliedAt = kernel.CurrentGlobalRevision;
		w.Trigger(w.G1, kind, 11, 20);
		Assert.Equal(revision + 1, appliedAt);
		Assert.Equal(kind, Assert.Single(w.G2Events).Kind);
		Assert.Empty(w.G1Events);
	}

	[Fact]
	public void DisabledOrMalformedDestruction_NeverRunsOnTheHost()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		Assert.True(kernel.TryExecuteCommand(new RecordTrapStateCommand(
			kernel.NextOperationId(), new ActorId(w.Host.SteamId), kernel.CurrentRunEpoch, AuthorityKind.HostOnly,
			EntityPosition.FromPlacement(10, 20), (int)EntityEventKind.CrystalFragileBroken, TrapPhase.Disabled, 0, 0), w.Host.SteamId, out _, out _));
		var revision = kernel.CurrentGlobalRevision;
		var refused = new List<ulong>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => refused.Add(id);
		Assert.True(guest.SendEntityEvent(BreakCrystal(10, 501)));
		Assert.True(guest.SendEntityEvent(BreakCrystal(11, 502, 502)));
		Assert.Equal([501ul, 502ul], refused);
		Assert.Equal(0, w.HostExecutions.Value);
		Assert.Empty(w.G2Events);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
	}

	[Fact]
	public void DuplicateDropId_StopsNativeObservationAndRejectsOnlyUncommittedCopies()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		Assert.True(kernel.TrySpawnCarried(w.G1.SteamId, 501, "rock", new(), out _, out _));
		var revision = kernel.CurrentGlobalRevision;
		var projected = new List<ulong>();
		w.Host.Services.GetRequiredService<IItemControl>().ItemSpawned += item => projected.Add(item.ItemId);

		var refused = new List<ulong>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => refused.Add(id);
		Assert.True(guest.SendEntityEvent(BreakCrystal(10, 501, 503, 503)));
		Assert.Equal(503ul, Assert.Single(refused));
		Assert.Equal(0, w.HostExecutions.Value);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Empty(projected);
		Assert.Empty(w.G1Events);
		Assert.Empty(w.G2Events);

		Assert.True(guest.SendEntityEvent(BreakCrystal(11, 502)));
		Assert.Equal(1, w.HostExecutions.Value);
		Assert.Equal(revision + 1, kernel.CurrentGlobalRevision);
		Assert.Equal(502ul, Assert.Single(projected));
		Assert.Empty(Assert.Single(w.G2Events).Drops);
		Assert.Empty(w.G1Events);
	}

	private static EntityEventMsg BreakCrystal(float x, params ulong[] ids)
	{
		var msg = new EntityEventMsg { Kind = EntityEventKind.CrystalFragileBroken, Position = new(x, 20) };
		foreach (var id in ids)
		{
			msg.Drops.Add(new TrapDropEntryMsg { ItemId = id, Item = new CharacterItemMsg { ItemId = "rock", Condition = 1f }, Position = new(x, 20) });
		}
		return msg;
	}

	[Fact]
	public void TwoFragileCrystalsInOneCell_KeepSeparatePlacementsAndDrops()
	{
		using var w = EntityEventSimWorld.Create();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		Assert.True(guest.SendEntityEvent(BreakCrystal(10.125f, 501)));
		Assert.True(guest.SendEntityEvent(BreakCrystal(10.875f, 502)));
		Assert.Equal(2, w.HostExecutions.Value);
		w.SendCheckpoint(w.G2);
		w.SendCheckpoint(w.G2);
		Assert.Equal(2, w.G2Replays.Value);
		Assert.Equal(2, w.Snapshots(w.G2).Count);
		Assert.All(w.Snapshots(w.G2), rows =>
		{
			Assert.Equal(2, rows.Count);
			Assert.Contains(rows, row => row.ExactPlacement && row.Position.X == 10.125f && row.Position.Y == 20);
			Assert.Contains(rows, row => row.ExactPlacement && row.Position.X == 10.875f && row.Position.Y == 20);
		});
		foreach (var node in new[] { w.Host, w.G1, w.G2 })
		{
			var state = node.Services.GetRequiredService<ItemKernelAuthority>().QueryWorldEntities()!;
			var items = node.Services.GetRequiredService<IItemControl>();
			foreach (var x in new[] { 10.125f, 10.875f })
			{
				var point = EntityPosition.FromPlacement(x, 20);
				Assert.Contains(state.Consumptions, fact => fact.Position == point);
				Assert.Contains(state.TrapStates, fact => fact.Position == point);
			}
			Assert.NotNull(items.FindJudgedItem(501));
			Assert.NotNull(items.FindJudgedItem(502));
		}
	}

	[Fact]
	public void AbsentFragileCrystal_CannotCommitADropOrConsumeAnotherPlacement()
	{
		using var w = EntityEventSimWorld.Create();
		var host = w.Host.Services;
		var world = host.GetRequiredService<IWorldControl>();
		var relay = new TrapEventRelay(world, host.GetRequiredService<TrapStateRegistry>(),
			host.GetRequiredService<IItemControl>(), new(), NullLogger.Instance);
		var refused = new List<ulong>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => refused.Add(id);
		var msg = BreakCrystal(10.125f, 503);
		msg.Generation = world.CurrentGeneration;
		Assert.False(relay.TryRelay(w.G1.SteamId, msg, () => Assert.Fail("unexpected playback"), () => null));
		Assert.Equal(503ul, Assert.Single(refused));
		Assert.Empty(w.G2Events);
		Assert.Empty((host.GetRequiredService<ItemKernelAuthority>().QueryWorldEntities() ?? WorldEntityState.Empty).Consumptions);
	}

	[Fact]
	public void SameCrystalRace_DoesNotTombstoneTheWinnerOrCreateTheOtherRoll()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var first = w.G1.Services.GetRequiredService<IWorldControl>();
		var second = w.G2.Services.GetRequiredService<IWorldControl>();
		var refused = new List<(ulong, ItemRejectMsg.Reason)>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (_, _) => Assert.Fail("The winning copy must survive retransmission.");
		w.G2.Services.GetRequiredService<IItemControl>().ItemRejected += (id, reason) => refused.Add((id, reason));
		var trigger = BreakCrystal(10, 501);
		Assert.True(first.SendEntityEvent(trigger));
		var revision = kernel.CurrentGlobalRevision;
		Assert.True(first.SendEntityEvent(trigger));
		Assert.True(second.SendEntityEvent(BreakCrystal(10, 502)));
		Assert.Equal((502ul, ItemRejectMsg.Reason.TrapDropUnaccounted), Assert.Single(refused));
		Assert.Equal(1, w.HostExecutions.Value);
		Assert.Equal(revision, kernel.CurrentGlobalRevision);
		Assert.Single(w.G2Events);
		Assert.Empty(w.G1Events);
		foreach (var node in new[] { w.Host, w.G1, w.G2 })
		{
			var items = node.Services.GetRequiredService<IItemControl>();
			Assert.NotNull(items.FindJudgedItem(501));
			Assert.Null(items.FindJudgedItem(502));
		}
	}

	[Fact]
	public void PendingHostTriggerReservesOnlyItsPlacementAndItsGeneration()
	{
		using var w = EntityEventSimWorld.Create();
		var host = w.Host.Services.GetRequiredService<IWorldControl>();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		var refused = new List<ulong>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => refused.Add(id);
		w.Pending.Enter(EntityEventKind.CrystalFragileBroken, 10, 20, 0, 100, host.CurrentGeneration!);
		Assert.True(guest.SendEntityEvent(BreakCrystal(10, 601)));
		Assert.Equal(601ul, Assert.Single(refused));
		Assert.Equal(0, w.HostExecutions.Value);
		Assert.True(guest.SendEntityEvent(BreakCrystal(10.75f, 602)));
		Assert.Equal(1, w.HostExecutions.Value);
		Assert.True(w.Pending.TryFlush(102, out var pending));
		Assert.True(host.SendEntityEvent(Assert.Single(pending)));
		Assert.True(guest.SendEntityEvent(BreakCrystal(10, 603)));
		Assert.Equal([601ul, 603ul], refused);
		Assert.Equal(1, w.HostExecutions.Value);
		Assert.Equal(2, w.G2Events.Count);
	}

	[Fact]
	public void FailedSendAndStaleOrUnstampedReportsDoNotReachTheCurrentLayer()
	{
		using var w = EntityEventSimWorld.Create();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		w.Driver.Network.SetFaults(w.G1.SteamId, w.Host.SteamId, new LinkFaults { Down = true });
		Assert.False(guest.SendEntityEvent(BreakCrystal(10, 601)));
		w.Driver.Network.ClearFaults(w.G1.SteamId, w.Host.SteamId);
		var stale = BreakCrystal(10, 602);
		stale.Generation = guest.CurrentGeneration!;
		stale.Generation.LayerIndex++;
		Assert.False(guest.SendEntityEvent(stale));
		w.HostChannel.FireEntityEventReceived(w.G1.SteamId, stale);
		w.HostChannel.FireEntityEventReceived(w.G1.SteamId, BreakCrystal(10, 603));
		Assert.Empty(w.G2Events);
		Assert.Equal(0, w.HostExecutions.Value);
	}

	[Fact]
	public void RefusedAfterNativeObservation_AnswersTheUncommittedDrops()
	{
		using var w = EntityEventSimWorld.Create();
		var kernel = w.Host.Services.GetRequiredService<ItemKernelAuthority>();
		var refused = new List<ulong>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => refused.Add(id);
		w.HostExecuted += msg => Assert.True(kernel.TrySpawnCarried(w.Host.SteamId, 602, "rock", new(), out _, out _));
		Assert.True(w.G1.Services.GetRequiredService<IWorldControl>().SendEntityEvent(BreakCrystal(10, 601, 602)));
		Assert.Equal(601ul, Assert.Single(refused));
		Assert.Equal(1, w.HostExecutions.Value);
		Assert.Empty(w.G2Events);
		Assert.Null(kernel.FindItem(601));
		Assert.NotNull(kernel.FindItem(602));
		Assert.Empty((kernel.QueryWorldEntities() ?? WorldEntityState.Empty).Consumptions);
	}

	[Fact]
	public void JoinReplay_SkipsObservationOfAnAlreadyRecordedMechanism()
	{
		using var w = EntityEventSimWorld.Create();
		var services = w.Host.Services;
		var world = services.GetRequiredService<IWorldControl>();
		var relay = new TrapEventRelay(world, services.GetRequiredService<TrapStateRegistry>(),
			services.GetRequiredService<IItemControl>(), new(), NullLogger.Instance);
		const EntityEventKind kind = EntityEventKind.SpikeStabbed;
		w.Trigger(w.Host, kind, 10, 20);
		Assert.True(relay.AlreadyConsumed(kind, 10.1f, 20));
		Assert.False(relay.AlreadyConsumed(kind, 11, 20));
		Assert.False(relay.AlreadyConsumed(EntityEventKind.JumpPadLaunched, 10, 20));
		var report = new EntityEventMsg { Kind = kind, Position = new(10.1f, 20), Generation = world.CurrentGeneration };
		Assert.False(relay.TryRelay(w.G1.SteamId, report, () => Assert.Fail("duplicate playback"), () =>
		{
			Assert.Fail("duplicate observation");
			return default;
		}));
		Assert.Single(w.G2Events);
	}

	[Fact]
	public void LivePlaybackIsLocalToOneKindPlacementLayerAndSession()
	{
		using var w = EntityEventSimWorld.Create();
		var services = w.G1.Services;
		var world = services.GetRequiredService<IWorldControl>();
		var relay = new TrapEventRelay(world, services.GetRequiredService<TrapStateRegistry>(),
			services.GetRequiredService<IItemControl>(), new(), NullLogger.Instance);
		var generation = world.CurrentGeneration!;
		const EntityEventKind kind = EntityEventKind.CrystalFragileBroken;
		Assert.True(relay.BeginEffect(generation, kind, 10, 20));
		Assert.False(relay.BeginEffect(generation, kind, 10, 20));
		Assert.True(relay.BeginEffect(generation, kind, 10.1f, 20));
		Assert.True(relay.BeginEffect(generation, kind, 11, 20));
		Assert.True(relay.BeginEffect(generation, EntityEventKind.MedStationHealed, 10, 20));
		Assert.True(relay.BeginEffect(generation, EntityEventKind.JumpPadLaunched, 10, 20));
		Assert.True(relay.BeginEffect(generation, EntityEventKind.JumpPadLaunched, 10, 20));
		generation.LayerIndex++;
		Assert.True(relay.BeginEffect(generation, kind, 10, 20));
		relay.Reset();
		Assert.True(relay.BeginEffect(generation, kind, 10, 20));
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
	public void LoosePadLaunch_ComesOnlyFromHostPhysicsAndCarriesNoLoot()
	{
		using var w = EntityEventSimWorld.Create();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		const EntityEventKind kind = EntityEventKind.JumpPadLaunched;
		var msg = new EntityEventMsg { Kind = kind, Generation = guest.CurrentGeneration!, Extra = 1, Position = new NetVector2Msg(10, 20) };
		Assert.False(guest.SendEntityEvent(msg));
		w.HostChannel.FireEntityEventReceived(w.G1.SteamId, msg);
		var withDrops = BreakCrystal(10, 712);
		withDrops.Kind = kind;
		withDrops.Extra = 0;
		withDrops.Generation = guest.CurrentGeneration!;
		w.HostChannel.FireEntityEventReceived(w.G1.SteamId, withDrops);
		w.Trigger(w.Host, kind, 10, 20, extra: 2);
		Assert.Empty(w.G2Events);
		Assert.Equal(0, w.HostExecutionsOf(kind));
		w.Trigger(w.Host, kind, 10, 20, extra: 1);
		Assert.Equal(1, Assert.Single(w.G1Events).Extra);
		Assert.Equal(1, Assert.Single(w.G2Events).Extra);
	}

	[Fact]
	public void GuestTrigger_RelayedToOtherGuest_SourceExcluded()
	{
		var w = EntityEventSimWorld.Create();
		w.Trigger(w.G1, EntityEventKind.MinePressed, 10f, 20f);

		Assert.True(w.G2Events.Count == 1,
			$"the other guest must get exactly one copy, got {w.G2Events.Count} (host executed {w.HostExecutions.Value} time(s))");
		Assert.True(w.G2Events[0].Kind == EntityEventKind.MinePressed, "the relay carries the event");
		Assert.True(w.G2Events[0].Position.X == 10f && w.G2Events[0].Position.Y == 20f, "the position key rides through");
		Assert.Empty(w.G1Events);
	}

	[Fact]
	public void MemberCanOnlyPressLiveMineWithoutDropClaims()
	{
		using var w = EntityEventSimWorld.Create();
		var rejected = new List<ulong>();
		w.G1.Services.GetRequiredService<IItemControl>().ItemRejected += (id, _) => rejected.Add(id);
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		var result = BreakCrystal(10, 711);
		result.Kind = EntityEventKind.MineExploded;
		result.Generation = guest.CurrentGeneration!;
		Assert.False(guest.SendEntityEvent(result));
		w.HostChannel.FireEntityEventReceived(w.G1.SteamId, result);
		var press = BreakCrystal(10, 712);
		press.Kind = EntityEventKind.MinePressed;
		Assert.True(guest.SendEntityEvent(press));
		Assert.Equal(new ulong[] { 711, 712 }, rejected);
		Assert.Empty(w.G2Events);

		w.Trigger(w.Host, EntityEventKind.MineExploded, 10f, 20f);
		w.Trigger(w.G1, EntityEventKind.MinePressed, 10f, 20f);
		Assert.Equal(0, w.HostExecutions.Value);
		Assert.Equal(EntityEventKind.MineExploded, Assert.Single(w.G2Events).Kind);
		w.Trigger(w.G1, EntityEventKind.MinePressed, 11f, 20f);
		Assert.Equal(1, w.HostExecutions.Value);
	}

	[Fact]
	public void HostTrigger_BroadcastToEveryGuest()
	{
		var w = EntityEventSimWorld.Create();
		w.Trigger(w.Host, EntityEventKind.SpikeStabbed, 5f, 5f);

		Assert.True(w.G1Events.Count == 1 && w.G2Events.Count == 1, $"both guests must get one copy (g1: {w.G1Events.Count}, g2: {w.G2Events.Count})");
	}

	[Fact]
	public void FluidInteraction_RelaysOnlyAfterTheGridOwnerAcceptsAndExcludesSource()
	{
		using var w = EntityEventSimWorld.Create();
		var host = w.Host.Services.GetRequiredService<IWorldControl>();
		var guest = w.G1.Services.GetRequiredService<IWorldControl>();
		Assert.True(((ISessionControl)w.Host.Session).TryGetMember(w.G1.SteamId, out var member));
		var drinks = new List<FluidInteractionMsg>();
		var reports = new List<FluidInteractionMsg>();
		var echoes = new List<FluidInteractionMsg>();
		host.FluidInteractionReceived += (_, msg) => reports.Add(msg);
		guest.FluidInteractionReceived += (_, msg) => echoes.Add(msg);
		w.G2.Services.GetRequiredService<IWorldControl>().FluidInteractionReceived += (_, msg) => drinks.Add(msg);

		var request = new FluidInteractionMsg
		{
			Kind = FluidInteractionMsg.KindDrink,
			X = 2,
			Y = 3,
			Liquid = 7,
		};
		member.InWorld = false;
		guest.SendFluidInteraction(request);
		member.InWorld = true;
		guest.SendFluidInteraction(new FluidInteractionMsg { Kind = 99, Liquid = 7 });
		guest.SendFluidInteraction(new FluidInteractionMsg { Kind = FluidInteractionMsg.KindDrink });
		Assert.Empty(reports);
		guest.SendFluidInteraction(request);
		Assert.Equal(7, Assert.Single(reports).Liquid);
		Assert.Empty(drinks);

		host.FluidInteractionReceived += host.BroadcastFluidInteraction;
		guest.SendFluidInteraction(request);
		var accepted = Assert.Single(drinks);
		Assert.Equal((2, 3, (byte)7), (accepted.X, accepted.Y, accepted.Liquid));
		Assert.Empty(echoes);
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
