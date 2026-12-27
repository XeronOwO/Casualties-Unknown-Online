using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Tests.Session;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CasualtiesUnknownOnline.Tests.World;

public class WorldEntityProjectionTests
{
	private const ulong HostId = 1001;
	private const ulong LobbyId = 9001;
	private static readonly EntityPosition Crate = EntityPosition.FromPlacement(3.1f, 4.2f) with { PrefabId = "medcrate" };

	[Fact]
	public void HostReports_CommitKernelWorldEntities()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

		world.ReportTrapConsumed(EntityEventKind.MineExploded, 1.2f, 2.8f, 5);
		world.ReportOpenedEntity(Crate);
		world.ReportBuildingEntityHealth(5.1f, 6.2f, 7.5f);

		var state = authority.QueryWorldEntities();
		Assert.NotNull(state);
		var trap = Assert.Single(state!.Consumptions);
		Assert.Equal(1, trap.Position.X);
		Assert.Equal(2, trap.Position.Y);
		Assert.Equal((int)EntityEventKind.MineExploded, trap.Kind);
		Assert.Equal(5, trap.Extra);

		var opened = Assert.Single(state.OpenedEntities);
		Assert.Equal(Crate, opened.Position);

		var health = Assert.Single(state.BuildingHealth);
		Assert.Equal(new EntityPosition(5, 6), health.Position);
		Assert.Equal(7.5f, health.Health);
	}

	[Fact]
	public void GuestCheckpointRestore_ProjectsNonOneShotTrapStateFacts()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		guest.Steam.FireLobbyEntered(LobbyId);

		var hostWorld = host.Services.GetRequiredService<IWorldControl>();
		var hostAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
		hostWorld.ReportTrapState(EntityEventKind.BearTrapClamped, 7.2f, 8.8f, 3);

		var projection = guest.Services.GetRequiredService<WorldEntityKernelProjection>();
		IReadOnlyList<EntityEventMsg>? traps = null;
		projection.TrapSnapshotProjected += list => traps = list;

		var guestAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(guestAuthority.Restore(hostAuthority.CreateCheckpoint()).Success);

		Assert.NotNull(traps);
		var trap = Assert.Single(traps!);
		Assert.Equal(EntityEventKind.BearTrapClamped, trap.Kind);
		Assert.Equal(3, trap.Extra);
		Assert.True(trap.ExactPlacement);
		Assert.Equal(7.2f, trap.Position.X);
		Assert.Equal(8.8f, trap.Position.Y);

		hostWorld.ReportTrapState(EntityEventKind.BearTrapReleased, 7.2f, 8.8f, 0);
		hostWorld.ReportTrapState(EntityEventKind.BearTrapClamped, 7.25f, 8.8f, 0);
		Assert.True(guestAuthority.Restore(hostAuthority.CreateCheckpoint()).Success);
		Assert.Equal(2, traps.Count);
		Assert.Contains(traps, row => row.Kind == EntityEventKind.BearTrapReleased && row.Position.X == 7.2f);
		Assert.Contains(traps, row => row.Kind == EntityEventKind.BearTrapClamped && row.Position.X == 7.25f);
	}

	[Fact]
	public void PaidPodCheckpoint_RecoversTheExactMountAndPaymentWithoutTheLiveBatch()
	{
		const ulong guestId = 2001;
		const ulong kit = 11;
		const ulong otherKit = 12;
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, guestId];
		guest.Steam.FireLobbyEntered(LobbyId);
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(authority.TrySpawnCarried(guestId, kit, "drillrepairkit", new(), out _, out _));
		Assert.True(authority.TrySpawnCarried(HostId, otherKit, "drillrepairkit", new(), out _, out _));
		var pod = EntityPosition.FromPlacement(7.125f, 8.25f) with { PrefabId = "drillpod" };
		CommittedBatch? commit = null;
		authority.BatchCommitted += batch => commit = batch;
		var states = host.Services.GetRequiredService<TrapStateRegistry>();
		Assert.True(states.TryRepairDrillPod(guestId, pod, kit));
		Assert.Equal(guestId, commit!.Actor.Value);
		Assert.False(states.TryRepairDrillPod(HostId, pod, otherKit));

		IReadOnlyList<EntityEventMsg>? projected = null;
		guest.Services.GetRequiredService<WorldEntityKernelProjection>().TrapSnapshotProjected += rows => projected = rows;
		var receivingAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(receivingAuthority.Restore(authority.CreateCheckpoint()).Success);
		var fact = Assert.Single(projected!);
		Assert.Equal(EntityEventKind.DrillPodRepaired, fact.Kind);
		Assert.True(fact.ExactPlacement);
		Assert.Equal(7.125f, fact.Position.X);
		Assert.Equal(8.25f, fact.Position.Y);
		Assert.Equal(ItemLocationKind.Terminal, receivingAuthority.FindItem(kit)!.Value.Location.Kind);
		Assert.Equal(ItemLocationKind.Carried, receivingAuthority.FindItem(otherKit)!.Value.Location.Kind);
	}

	[Fact]
	public void FanBladeBatch_DistinguishesFansInTheSameCellAndRejectsRepeatScrap()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		guest.Steam.FireLobbyEntered(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var hostAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
		var batches = new List<CommittedBatch>();
		hostAuthority.BatchCommitted += batches.Add;

		var malformed = Break(null, 1, 8);
		malformed.ExactPlacement = false;
		Assert.False(world.SendEntityEvent(malformed));
		malformed = Break(42, 1, 8);
		malformed.CreationKey!.Id = "";
		Assert.False(world.SendEntityEvent(malformed));
		malformed.CreationKey.Id = "fan";
		malformed.CreationKey.CreatorSteamId = 0;
		Assert.False(world.SendEntityEvent(malformed));
		malformed.CreationKey.CreatorSteamId = HostId;
		malformed.ExactPlacement = true;
		Assert.False(world.SendEntityEvent(malformed));
		world.ReportTrapState(EntityEventKind.FanBladesChanged, 7.5f, 8.5f, 1);
		Assert.Empty(batches);
		Assert.Null(hostAuthority.FindItem(ItemInstanceIds.Compose(8, HostId)));

		Assert.True(world.SendEntityEvent(Break(10, 1, 1)));
		Assert.False(world.SendEntityEvent(Break(10, 1, 2)));
		Assert.True(world.SendEntityEvent(Break(11, 2, 3)));
		Assert.True(world.SendEntityEvent(Break(10, 3, 4)));
		Assert.False(world.SendEntityEvent(Break(10, 2, 5)));
		Assert.True(world.SendEntityEvent(Break(null, 1, 6, 7.125f)));
		Assert.True(world.SendEntityEvent(Break(null, 2, 7, 7.25f)));

		Assert.Equal(5, batches.Count);
		Assert.All(batches, batch =>
		{
			var position = Assert.Single(batch.Events.OfType<TrapStateChangedEvent>()).Position;
			Assert.True(position.IsExact());
			if (position.CreationSequence != 0)
			{
				Assert.Equal("fan", position.PrefabId);
			}
			Assert.Single(batch.Events.OfType<ItemSpawnedEvent>());
		});

		IReadOnlyList<EntityEventMsg>? projected = null;
		var projection = guest.Services.GetRequiredService<WorldEntityKernelProjection>();
		projection.TrapSnapshotProjected += facts => projected = facts;
		var guestAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(guestAuthority.Restore(hostAuthority.CreateCheckpoint()).Success);
		Assert.NotNull(projected);
		var masksByCreation = projected!.Where(fact => fact.CreationKey is not null)
			.ToDictionary(fact => fact.CreationKey!.CreationSequence, fact => fact.Extra);
		Assert.Equal(2, masksByCreation.Count);
		Assert.All(projected.Where(fact => fact.CreationKey is not null), fact =>
		{
			Assert.Equal("fan", fact.CreationKey!.Id);
			Assert.Equal(HostId, fact.CreationKey.CreatorSteamId);
			Assert.Equal(fact.CreationKey.CreationSequence, EntityEventProfiles.ReadExactAddress(fact)!.Value.CreationSequence);
		});
		Assert.Equal(3, masksByCreation[10]);
		Assert.Equal(2, masksByCreation[11]);
		var masksByPlacement = projected!.Where(fact => fact.ExactPlacement)
			.ToDictionary(fact => fact.Position.X, fact => fact.Extra);
		Assert.Equal(2, masksByPlacement.Count);
		Assert.Equal(1, masksByPlacement[7.125f]);
		Assert.Equal(2, masksByPlacement[7.25f]);
		Assert.All(projected!, fact => Assert.Empty(fact.Drops));

		static EntityEventMsg Break(uint? sequence, byte mask, ulong itemCounter, float x = 7.5f)
		{
			var itemId = ItemInstanceIds.Compose(itemCounter, HostId);
			return new EntityEventMsg
			{
				Kind = EntityEventKind.FanBladesChanged,
				Position = new NetVector2Msg(x, 8.5f),
				CreationKey = sequence is { } key
					? new RuntimeEntityKeyMsg { Id = "fan", CellX = 7, CellY = 8, CreatorSteamId = HostId, CreationSequence = key }
					: null,
				ExactPlacement = sequence is null,
				Extra = mask,
				Drops = [new TrapDropEntryMsg { ItemId = itemId, Item = new CharacterItemMsg { ItemId = "scrapmetal", InstanceId = itemId }, Position = new NetVector2Msg(7f, 8f) }],
			};
		}
	}

	[Fact]
	public void GuestCheckpointRestore_SkipsTransientRepeatableTrapStates()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		guest.Steam.FireLobbyEntered(LobbyId);

		var hostWorld = host.Services.GetRequiredService<IWorldControl>();
		var hostAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
		hostWorld.ReportTrapState(EntityEventKind.TurretFired, 1.2f, 2.8f, 0);
		hostWorld.ReportTrapState(EntityEventKind.GeyserActivated, 3.4f, 4.6f, 0);
		hostWorld.ReportTrapState(EntityEventKind.BearTrapClamped, 7.2f, 8.8f, 3);

		var projection = guest.Services.GetRequiredService<WorldEntityKernelProjection>();
		IReadOnlyList<EntityEventMsg>? traps = null;
		projection.TrapSnapshotProjected += list => traps = list;

		var guestAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(guestAuthority.Restore(hostAuthority.CreateCheckpoint()).Success);

		Assert.NotNull(traps);
		Assert.DoesNotContain(traps!, t => t.Kind == EntityEventKind.TurretFired);
		Assert.DoesNotContain(traps!, t => t.Kind == EntityEventKind.GeyserActivated);
		Assert.Contains(traps!, t => t.Kind == EntityEventKind.BearTrapClamped);
	}

	[Fact]
	public void GuestCheckpointRestore_FiltersPreExistingTransientTrapStateFacts()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		guest.Steam.FireLobbyEntered(LobbyId);

		// Seed old transient facts directly into the kernel state table. This
		// simulates a checkpoint created before the classification fix: the
		// projection must filter them even when they already exist.
		var hostAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(hostAuthority.TryExecuteCommand(
			new RecordTrapStateCommand(
				new OperationId(1),
				new ActorId(HostId),
				new RunEpoch(1),
				AuthorityKind.HostOnly,
				new EntityPosition(1, 2),
				(int)EntityEventKind.TurretFired,
				TrapPhase.Triggered,
				0,
				100),
			HostId,
			out _,
			out _));
		Assert.True(hostAuthority.TryExecuteCommand(
			new RecordTrapStateCommand(
				new OperationId(2),
				new ActorId(HostId),
				new RunEpoch(1),
				AuthorityKind.HostOnly,
				new EntityPosition(3, 4),
				(int)EntityEventKind.GeyserActivated,
				TrapPhase.Triggered,
				0,
				200),
			HostId,
			out _,
			out _));

		var projection = guest.Services.GetRequiredService<WorldEntityKernelProjection>();
		IReadOnlyList<EntityEventMsg>? traps = null;
		projection.TrapSnapshotProjected += list => traps = list;

		var guestAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(guestAuthority.Restore(hostAuthority.CreateCheckpoint()).Success);

		// The projection only raises when at least one non-skipped state exists,
		// so null is the correct "no transient facts projected" result here.
		Assert.True(traps is null || traps.Count == 0, "transient turret/geyser state must not reach the checkpoint projection");
		Assert.DoesNotContain(traps ?? [], t => t.Kind == EntityEventKind.TurretFired);
		Assert.DoesNotContain(traps ?? [], t => t.Kind == EntityEventKind.GeyserActivated);
	}

	[Fact]
	public void HostReports_CommitKernelTrapStateFacts()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

		world.ReportTrapState(EntityEventKind.MinePressed, 1.2f, 2.8f, 0);
		world.ReportTrapState(EntityEventKind.MineExploded, 1.2f, 2.8f, 0);

		var state = authority.QueryWorldEntities();
		Assert.NotNull(state);
		Assert.Equal(2, state!.TrapStates.Count);
		Assert.Contains(state.TrapStates, s => s.Position == new EntityPosition(1, 2)
			&& s.Kind == (int)EntityEventKind.MinePressed
			&& s.Phase == TrapPhase.Warning);
		Assert.Contains(state.TrapStates, s => s.Position == new EntityPosition(1, 2)
			&& s.Kind == (int)EntityEventKind.MineExploded
			&& s.Phase == TrapPhase.Triggered);
	}

	[Fact]
	public void HostReportTrapEvent_CommitsOneAtomicKernelBatch()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

		CommittedBatch? captured = null;
		authority.BatchCommitted += batch => captured = batch;

		world.ReportTrapEvent(
			EntityEventKind.MineExploded,
			1.2f,
			2.8f,
			5,
			0f,
			[
				new BuildingEntityHealthEntryMsg { X = 3.4f, Y = 6.8f, Health = 7f },
			]);

		Assert.NotNull(captured);
		Assert.Equal(4, captured!.Events.Count);
		Assert.Contains(captured.Events, e => e is TrapConsumedEvent);
		Assert.Contains(captured.Events, e => e is TrapStateChangedEvent);
		Assert.Contains(captured.Events, e => e is BuildingEntityHealthUpdatedEvent);

		var state = authority.QueryWorldEntities();
		Assert.NotNull(state);
		Assert.Single(state!.Consumptions);
		Assert.Single(state.TrapStates);
		Assert.Equal(2, state.BuildingHealth.Count);
	}

	[Fact]
	public void HostReportTrapEvent_WithDrops_CommitsTrapAndItemSpawnsInOneBatch()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		var items = host.Services.GetRequiredService<IItemControl>();

		CommittedBatch? captured = null;
		authority.BatchCommitted += batch => captured = batch;
		WorldItem? projected = null;
		items.ItemSpawned += w => projected = w;

		world.ReportTrapEvent(
			EntityEventKind.MineExploded,
			1.2f,
			2.8f,
			5,
			0f,
			null,
			[
				new TrapDropEntryMsg
				{
					ItemId = 501,
					Item = new CharacterItemMsg { ItemId = "rock", Condition = 1f },
					Position = new NetVector2Msg(1.2f, 2.8f),
				},
			],
			dropActor: 2001);

		Assert.NotNull(captured);
		Assert.Contains(captured!.Events, e => e is TrapConsumedEvent);
		Assert.Contains(captured.Events, e => e is TrapStateChangedEvent);
		Assert.Contains(captured.Events, e => e is ItemSpawnedEvent);
		Assert.Single(authority.QueryItems().Values.Where(i => i.Identity.InstanceId == 501));
		Assert.NotNull(projected);
		Assert.Equal(501ul, projected!.Value.ItemId);
	}

	[Fact]
	public void HostReportTrapEvent_WithNegativePostBlastHealth_CommitsTheBatchAndFloorsTheFacts()
	{
		// The game keeps damaging a destroyed entity: the trap applier's own
		// explosion leaves the trap hundreds below zero, and the blast leaves the
		// entities it damaged below zero too (batch 20261019-a read -751.9034 and
		// -900.2673 on the machine). Both ride the ONE atomic trap composite
		// together with the consumption and the accepted drop, so the whole batch
		// — drop included — must survive the raw physical reading, and the kernel
		// fact must say 0 (= destroyed).
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);

		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();

		CommittedBatch? captured = null;
		authority.BatchCommitted += batch => captured = batch;

		world.ReportTrapEvent(
			EntityEventKind.MineExploded,
			1.2f,
			2.8f,
			5,
			-751.9034f,
			[
				new BuildingEntityHealthEntryMsg { X = 3.4f, Y = 6.8f, Health = -900.2673f },
			],
			[
				new TrapDropEntryMsg
				{
					ItemId = 501,
					Item = new CharacterItemMsg { ItemId = "rock", Condition = 1f },
					Position = new NetVector2Msg(1.2f, 2.8f),
				},
			],
			dropActor: 2001);

		Assert.NotNull(captured);
		var healthEvents = captured!.Events.OfType<BuildingEntityHealthUpdatedEvent>().ToList();
		Assert.Equal(2, healthEvents.Count);
		Assert.All(healthEvents, e => Assert.Equal(0f, e.Health));
		Assert.Contains(captured.Events, e => e is TrapConsumedEvent);
		Assert.Contains(captured.Events, e => e is TrapStateChangedEvent);
		Assert.Contains(captured.Events, e => e is ItemSpawnedEvent);

		var state = authority.QueryWorldEntities();
		Assert.NotNull(state);
		Assert.Equal(2, state!.BuildingHealth.Count);
		Assert.All(state.BuildingHealth, health => Assert.Equal(0f, health.Health));
		Assert.Single(authority.QueryItems().Values.Where(i => i.Identity.InstanceId == 501));
	}

	[Fact]
	public void GuestCheckpointRestore_ProjectsKernelWorldEntities()
	{
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		guest.Steam.FireLobbyEntered(LobbyId);

		var hostWorld = host.Services.GetRequiredService<IWorldControl>();
		var hostAuthority = host.Services.GetRequiredService<ItemKernelAuthority>();
		hostWorld.ReportTrapConsumed(EntityEventKind.MineExploded, 1.2f, 2.8f, 5);
		hostWorld.ReportOpenedEntity(Crate);
		hostWorld.ReportBuildingEntityHealth(5.1f, 6.2f, 7.5f);

		var projection = guest.Services.GetRequiredService<WorldEntityKernelProjection>();
		IReadOnlyList<EntityEventMsg>? traps = null;
		IReadOnlyList<OpenedEntityFact>? opened = null;
		IReadOnlyList<BuildingEntityHealthEntryMsg>? health = null;
		projection.TrapSnapshotProjected += list => traps = list;
		projection.OpenedEntitiesProjected += list => opened = list;
		projection.BuildingHealthProjected += list => health = list;

		var guestAuthority = guest.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(guestAuthority.Restore(hostAuthority.CreateCheckpoint()).Success);

		Assert.NotNull(traps);
		Assert.Equal(5, Assert.Single(traps!).Extra);
		Assert.Equal(Crate, Assert.Single(opened!).Position);
		Assert.Equal(6.5f, Assert.Single(health!).Y);
		Assert.Equal(7.5f, Assert.Single(health!).Health);
	}

	[Fact]
	public void HostCheckpointRestore_ArmsTheWorldEntryWriteWithTheFactsTheGuestProjects()
	{
		// The SAME restored fact table has two landing moments. A guest applies the
		// checkpoint to the world it already stands in, so the projection raises its
		// lists now; the host restores BEFORE the scene load, so the only world alive is
		// the layer being replaced and the facts wait for the world-entry seam. Both
		// paths must produce the same rows — there is one mapping, not two.
		var (_, host, guest) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		host.Steam.LobbyMembers = [HostId, 2001];
		guest.Steam.FireLobbyEntered(LobbyId);

		var hostWorld = host.Services.GetRequiredService<IWorldControl>();
		hostWorld.ReportTrapConsumed(EntityEventKind.MineExploded, 1.2f, 2.8f, 5);
		hostWorld.ReportOpenedEntity(Crate);
		hostWorld.ReportBuildingEntityHealth(5.1f, 6.2f, 7.5f);
		var checkpoint = host.Services.GetRequiredService<ItemKernelAuthority>().CreateCheckpoint();

		var guestProjection = guest.Services.GetRequiredService<WorldEntityKernelProjection>();
		IReadOnlyList<EntityEventMsg>? guestTraps = null;
		IReadOnlyList<OpenedEntityFact>? guestOpened = null;
		IReadOnlyList<BuildingEntityHealthEntryMsg>? guestHealth = null;
		guestProjection.TrapSnapshotProjected += list => guestTraps = list;
		guestProjection.OpenedEntitiesProjected += list => guestOpened = list;
		guestProjection.BuildingHealthProjected += list => guestHealth = list;
		Assert.True(guest.Services.GetRequiredService<ItemKernelAuthority>().Restore(checkpoint).Success);

		var hostProjection = host.Services.GetRequiredService<WorldEntityKernelProjection>();
		var raised = 0;
		hostProjection.TrapSnapshotProjected += _ => raised++;
		hostProjection.OpenedEntitiesProjected += _ => raised++;
		hostProjection.BuildingHealthProjected += _ => raised++;
		Assert.True(host.Services.GetRequiredService<ItemKernelAuthority>().Restore(checkpoint).Success);

		Assert.Equal(0, raised);
		var source = (IRestoredWorldEntitySource)hostProjection;
		Assert.True(source.HasPendingRestore);
		var pending = source.ReadPendingFacts();
		Assert.Equal(3, pending.Count);
		Assert.Equal(5, Assert.Single(pending.Traps).Extra);
		Assert.Equal(Assert.Single(guestTraps!).Extra, Assert.Single(pending.Traps).Extra);
		Assert.Equal(Crate, Assert.Single(guestOpened!).Position);
		Assert.Equal(Crate, Assert.Single(pending.Opened).Position);
		Assert.Equal(Assert.Single(guestHealth!).X, Assert.Single(pending.Health).X);
		Assert.Equal(Assert.Single(guestHealth!).Health, Assert.Single(pending.Health).Health);
	}

	[Fact]
	public void SoloCheckpointRestore_ArmsTheWorldEntryWriteToo()
	{
		// Solo play has no session role at all (SessionRole.None), and it restores the
		// same way a host does: the gate is "guest projects now, everyone else waits",
		// never "the host". The registry's live Report path is host-only, so the fact is
		// seeded straight into the kernel, exactly as the run that produced it would.
		var (_, solo, _) = HandshakeTests.CreateHostAndGuest();
		var soloAuthority = solo.Services.GetRequiredService<ItemKernelAuthority>();
		Assert.True(soloAuthority.TryExecuteCommand(
			new RecordOpenedEntityCommand(
				new OperationId(1),
				new ActorId(HostId),
				new RunEpoch(1),
				AuthorityKind.HostOnly,
				Crate),
			HostId,
			out _,
			out _));
		var checkpoint = soloAuthority.CreateCheckpoint();

		var projection = solo.Services.GetRequiredService<WorldEntityKernelProjection>();
		var raised = 0;
		projection.OpenedEntitiesProjected += _ => raised++;
		Assert.True(soloAuthority.Restore(checkpoint).Success);

		Assert.Equal(0, raised);
		var source = (IRestoredWorldEntitySource)projection;
		Assert.True(source.HasPendingRestore);
		Assert.Equal(Crate, Assert.Single(source.ReadPendingFacts().Opened).Position);
	}

	[Fact]
	public void PendingWorldEntryWrite_EndsOnCommitOrCancel_AndNeverTwice()
	{
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		world.ReportOpenedEntity(Crate);
		var checkpoint = authority.CreateCheckpoint();

		var projection = host.Services.GetRequiredService<WorldEntityKernelProjection>();
		var source = (IRestoredWorldEntitySource)projection;

		// Armed by a restore that has not reached the world-entry seam yet.
		Assert.True(authority.Restore(checkpoint).Success);
		Assert.True(source.HasPendingRestore);

		// The live world took every row.
		source.CommitPendingRestore();
		Assert.False(source.HasPendingRestore);

		// A layer-end restore's facts describe the layer being replaced: the arm is
		// cancelled (and logged), and a second cancel is a no-op rather than a throw.
		Assert.True(authority.Restore(checkpoint).Success);
		Assert.True(source.HasPendingRestore);
		source.CancelPendingRestore("the cut is a layer-end cut: its world-entity facts describe the layer being replaced");
		Assert.False(source.HasPendingRestore);
		source.CancelPendingRestore("nothing is armed");
		Assert.False(source.HasPendingRestore);
	}

	[Fact]
	public void SessionEnd_ReleasesThePendingWorldEntryWrite()
	{
		// A session end takes the layer the arm belongs to with it. Left armed, the next
		// generation would skip its layer-boundary reset (the seam treats a pending
		// restore as "keep the tables") and write a previous session's world-entity facts
		// into a new world.
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		// Resolved before the restore, like every production composition does: the
		// projection subscribes to the kernel's CheckpointRestored in its constructor, so
		// a first resolve AFTER a restore would never see that restore.
		var projection = host.Services.GetRequiredService<WorldEntityKernelProjection>();
		world.ReportOpenedEntity(Crate);
		Assert.True(authority.Restore(authority.CreateCheckpoint()).Success);

		var source = (IRestoredWorldEntitySource)projection;
		Assert.True(source.HasPendingRestore);

		host.Session.EndSession();

		Assert.False(source.HasPendingRestore);
	}

	[Fact]
	public void SessionEnd_ReportsTheWorldEntityHalfTheRestoreStillOwed()
	{
		// The release above is only half the story: the restore's account was waiting for
		// this half. A half that will never reach the live world must be accounted — with
		// its own name — rather than leaving the account awaiting a contribution forever.
		var (_, host, _) = HandshakeTests.CreateHostAndGuest();
		host.Steam.FireLobbyCreated(LobbyId);
		var world = host.Services.GetRequiredService<IWorldControl>();
		var authority = host.Services.GetRequiredService<ItemKernelAuthority>();
		var projection = host.Services.GetRequiredService<WorldEntityKernelProjection>();
		var audit = host.Services.GetRequiredService<WorldRestoreAudit>();
		var reports = new List<WorldRestoreLiveWriteReport>();
		audit.Reported += reports.Add;

		world.ReportOpenedEntity(Crate);
		Assert.True(authority.Restore(authority.CreateCheckpoint()).Success);
		var source = (IRestoredWorldEntitySource)projection;
		Assert.True(source.HasPendingRestore);

		// The account a Continue click opens for this attempt: the world-fact half (it
		// reported when the live world took it), the armed world-entity half, and the
		// restored item set the item domain armed alongside them.
		audit.BeginRestore("w-session-end", authority.RestoreSequence, [WorldRestoreHalf.WorldFacts, WorldRestoreHalf.WorldEntities, WorldRestoreHalf.WorldItems]);
		audit.LiveWriteFinished(
			WorldRestoreHalf.WorldFacts, authority.RestoreSequence, complete: true, refused: [], summary: "the live world took every restored fact");
		Assert.True(audit.AwaitingLiveWrite);

		host.Session.EndSession();

		Assert.False(source.HasPendingRestore);
		Assert.False(
			audit.AwaitingLiveWrite,
			"the released world-entity half must be accounted for, not awaited forever");
		var report = Assert.Single(reports);
		Assert.False(report.Complete);

		// Both halves the session ended with are named, each by itself: the count alone
		// could not tell them apart, and an account completed in place of the world-entity
		// half would have dropped it from the report without a word.
		Assert.Contains(report.Refused, entry => entry.Contains("world-entity", StringComparison.OrdinalIgnoreCase));
		Assert.Contains(report.Refused, entry => entry.Contains("generation reconcile", StringComparison.OrdinalIgnoreCase));
		Assert.Contains("world-entity", report.Summary, StringComparison.OrdinalIgnoreCase);
	}
}
