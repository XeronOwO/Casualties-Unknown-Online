using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Tests.Persistence;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Protocol.Wire;
using Xunit;
using System;
using System.IO;
using CasualtiesUnknownOnline.Application.Kernel;

namespace CasualtiesUnknownOnline.Tests.GameState;

public class WorldEntityDomainKernelTests
{
	private static readonly RunEpoch Epoch = new(1);
	private static readonly ActorId Host = new(1001);

	[Fact]
	public void RecordFacts_UpdatesKernelWorldEntityState()
	{
		var kernel = new GameStateKernel(Epoch);

		Assert.True(RecordTrap(kernel, 1, new EntityPosition(1, 2), kind: 1, extra: 7, triggeredAtMs: 100).IsAccepted);
		Assert.True(RecordHealth(kernel, 2, new EntityPosition(3, 4), 12.5f).IsAccepted);
		var crate = EntityPosition.FromPlacement(5.25f, 6.5f) with { PrefabId = "medcrate" };
		Assert.True(RecordOpened(kernel, 3, crate).IsAccepted);
		Assert.True(RecordStructure(kernel, 4, "casualties_unknown:biocontainer", 12, 34).IsAccepted);

		var state = kernel.QueryWorldEntities();
		Assert.NotNull(state);
		var trap = Assert.Single(state!.Consumptions);
		Assert.Equal(new EntityPosition(1, 2), trap.Position);
		Assert.Equal(1, trap.Kind);
		Assert.Equal(7, trap.Extra);
		Assert.Equal(100L, trap.TriggeredAtMs);

		var health = Assert.Single(state.BuildingHealth);
		Assert.Equal(new EntityPosition(3, 4), health.Position);
		Assert.Equal(12.5f, health.Health);

		var opened = Assert.Single(state.OpenedEntities);
		Assert.Equal(crate, opened.Position);
		Assert.Equal(new PlacedNativeStructureFact("casualties_unknown:biocontainer", 12, 34, Host.Value), Assert.Single(state.PlacedNativeStructures));
	}

	[Fact]
	public void ResetWorldEntities_ClearsAllFacts()
	{
		var kernel = new GameStateKernel(Epoch);
		Assert.True(RecordTrap(kernel, 1, new EntityPosition(1, 2), 1, 3, 10).IsAccepted);
		Assert.True(RecordHealth(kernel, 2, new EntityPosition(4, 5), 8f).IsAccepted);
		Assert.True(RecordOpened(kernel, 3, Crate).IsAccepted);
		Assert.True(RecordTrapState(kernel, 4, new EntityPosition(9, 10), 11, TrapPhase.Armed, 0, 100).IsAccepted);
		Assert.True(RecordStructure(kernel, 5, "casualties_unknown:lifepod", 5, 6).IsAccepted);

		var decision = kernel.Execute(
			new ResetWorldEntitiesCommand(new OperationId(6), Host, Epoch, AuthorityKind.HostOnly),
			new CommandContext(Epoch, Host));

		Assert.True(decision.IsAccepted);
		var state = kernel.QueryWorldEntities();
		Assert.NotNull(state);
		Assert.Empty(state!.Consumptions);
		Assert.Empty(state.BuildingHealth);
		Assert.Empty(state.OpenedEntities);
		Assert.Empty(state.TrapStates);
		Assert.Empty(state.PlacedNativeStructures);
	}

	[Fact]
	public void SamePositionTrap_KeepsTheFirstConsumptionOfEachKind()
	{
		var kernel = new GameStateKernel(Epoch);
		var position = new EntityPosition(1, 2);
		Assert.True(RecordTrap(kernel, 1, position, 1, 7, 100).IsAccepted);
		Assert.True(RecordTrap(kernel, 2, position, 2, 9, 200).IsAccepted);
		var revision = kernel.GlobalRevision;

		var duplicate = RecordTrap(kernel, 3, position, 1, 11, 300);
		Assert.False(duplicate.IsAccepted);
		Assert.Equal(RejectionReason.Conflict, duplicate.Rejection!.Reason);
		Assert.Equal(revision, kernel.GlobalRevision);
		var facts = kernel.QueryWorldEntities()!.Consumptions;
		Assert.Equal(2, facts.Count);
		Assert.Contains(new TrapConsumptionFact(position, 1, 7, 100), facts);
		Assert.Contains(new TrapConsumptionFact(position, 2, 9, 200), facts);
	}

	[Fact]
	public void DestroyedBuilding_RejectsPositiveHealthReport()
	{
		var kernel = new GameStateKernel(Epoch);
		var position = new EntityPosition(3, 4);
		Assert.True(RecordHealth(kernel, 1, position, 0f).IsAccepted);

		var decision = RecordHealth(kernel, 2, position, 10f);

		Assert.False(decision.IsAccepted);
		Assert.Equal(RejectionReason.InvalidTransition, decision.Rejection!.Reason);
	}

	[Fact]
	public void DestroyedBuilding_AllowsIdempotentZeroHealthReport()
	{
		var kernel = new GameStateKernel(Epoch);
		var position = new EntityPosition(3, 4);
		Assert.True(RecordHealth(kernel, 1, position, 0f).IsAccepted);

		var decision = RecordHealth(kernel, 2, position, 0f);

		Assert.True(decision.IsAccepted);
		Assert.Single(kernel.QueryWorldEntities()!.BuildingHealth);
	}

	[Fact]
	public void NonFiniteHealth_IsRejectedByInvariant()
	{
		// The fact invariant is "finite and non-negative": NaN and a POSITIVE
		// infinity are not physical readings the floor can make sense of, so they
		// stay a loud refusal instead of becoming a kernel fact (a +infinity health
		// would be broadcast and saved). A NEGATIVE infinity is below zero like any
		// destroyed reading and floors to 0 in DecideRecordHealth.
		var kernel = new GameStateKernel(Epoch);

		var nan = RecordHealth(kernel, 1, new EntityPosition(1, 2), float.NaN);
		Assert.False(nan.IsAccepted);
		Assert.Equal(RejectionReason.InvariantViolation, nan.Rejection!.Reason);

		var positiveInfinity = RecordHealth(kernel, 2, new EntityPosition(3, 4), float.PositiveInfinity);
		Assert.False(positiveInfinity.IsAccepted);
		Assert.Equal(RejectionReason.InvariantViolation, positiveInfinity.Rejection!.Reason);

		var negativeInfinity = RecordHealth(kernel, 3, new EntityPosition(5, 6), float.NegativeInfinity);
		Assert.True(negativeInfinity.IsAccepted);
		Assert.Equal(0f, Assert.Single(kernel.QueryWorldEntities()!.BuildingHealth).Health);
	}

	[Fact]
	public void OpeningReplacesOnlyItsOwnHealthAndCannotBeReplayedOrRevived()
	{
		var kernel = new GameStateKernel(Epoch);
		var sibling = Crate with { CreationSequence = 2 };
		Assert.True(RecordHealth(kernel, 1, Crate, 45f).IsAccepted);
		Assert.True(RecordHealth(kernel, 2, sibling, 63f).IsAccepted);
		Assert.True(RecordOpened(kernel, 3, Crate).IsAccepted);
		Assert.False(RecordOpened(kernel, 4, Crate).IsAccepted);
		Assert.False(RecordHealth(kernel, 5, Crate, 20f).IsAccepted);
		Assert.False(RecordOpened(kernel, 6, new EntityPosition(7, 8)).IsAccepted);
		Assert.False(RecordOpened(kernel, 7, sibling with { Placement = (7f, 8f) }).IsAccepted);
		var state = kernel.QueryWorldEntities()!;
		Assert.Equal(Crate, Assert.Single(state.OpenedEntities).Position);
		Assert.Equal(new BuildingEntityHealthFact(sibling, 63f), Assert.Single(state.BuildingHealth));
		Assert.True(RecordHealth(kernel, 8, sibling, 0f).IsAccepted);
		Assert.False(RecordOpened(kernel, 9, sibling).IsAccepted);
	}

	private static readonly EntityPosition Crate = new(7, 8) { PrefabId = "containercrate", CreatorId = Host.Value, CreationSequence = 1 };

	[Fact]
	public void RecordTrapState_UpdatesKernelWorldEntityState()
	{
		var kernel = new GameStateKernel(Epoch);
		var position = new EntityPosition(1, 2);

		Assert.True(RecordTrapState(kernel, 1, position, kind: 9, TrapPhase.Armed, extra: 0, ms: 10).IsAccepted);
		Assert.True(RecordTrapState(kernel, 2, position, kind: 9, TrapPhase.Triggered, extra: 3, ms: 20).IsAccepted);

		var state = kernel.QueryWorldEntities();
		Assert.NotNull(state);
		var trapState = Assert.Single(state!.TrapStates);
		Assert.Equal(position, trapState.Position);
		Assert.Equal(9, trapState.Kind);
		Assert.Equal(TrapPhase.Triggered, trapState.Phase);
		Assert.Equal(3, trapState.Extra);
		Assert.Equal(20L, trapState.TransitionedAtMs);
	}

	[Fact]
	public void IllegalTrapStateTransition_IsRejected()
	{
		var kernel = new GameStateKernel(Epoch);
		var position = new EntityPosition(3, 4);
		Assert.True(RecordTrapState(kernel, 1, position, 5, TrapPhase.Armed, 0, 10).IsAccepted);

		var decision = RecordTrapState(kernel, 2, position, 5, TrapPhase.Cooldown, 0, 20);

		Assert.False(decision.IsAccepted);
		Assert.Equal(RejectionReason.InvalidTransition, decision.Rejection!.Reason);
	}

	[Fact]
	public void DisabledTrapState_IsTerminal()
	{
		var kernel = new GameStateKernel(Epoch);
		var position = new EntityPosition(5, 6);
		Assert.True(RecordTrapState(kernel, 1, position, 7, TrapPhase.Disabled, 0, 10).IsAccepted);

		var decision = RecordTrapState(kernel, 2, position, 7, TrapPhase.Armed, 0, 20);

		Assert.False(decision.IsAccepted);
		Assert.Equal(RejectionReason.InvalidTransition, decision.Rejection!.Reason);
	}

	[Fact]
	public void WireBatchRoundTrip_PreservesTrapStateChangedEvent()
	{
		var source = new GameStateKernel(Epoch);
		var batch = RecordTrapState(source, 1, new EntityPosition(2, 3), 4, TrapPhase.Warning, 6, 700).Batch!;

		var restored = KernelWireMapper.FromWireBatch(KernelWireMapper.ToWireBatch(batch), Epoch);

		var @event = Assert.IsType<TrapStateChangedEvent>(Assert.Single(restored.Events));
		Assert.Equal(new EntityPosition(2, 3), @event.Position);
		Assert.Equal(4, @event.Kind);
		Assert.Equal(TrapPhase.Warning, @event.Phase);
		Assert.Equal(6, @event.Extra);
		Assert.Equal(700L, @event.TransitionedAtMs);
	}

	[Fact]
	public void WireCommandRoundTrip_BuildsRecordTrapStateCommand()
	{
		var header = new EnvelopeHeader
		{
			RunEpoch = Epoch.Value,
			SenderId = 1001,
			OperationId = 9,
		};
		var wire = new WireCommand
		{
			Kind = WireCommandKind.RecordTrapState,
			EntityPosition = new WireEntityPosition { X = 4, Y = 5 },
			EntityKind = 6,
			TrapPhase = (int)TrapPhase.Triggered,
			Extra = 2,
			TriggeredAtMs = 1234,
		};

		var command = Assert.IsType<RecordTrapStateCommand>(KernelWireMapper.FromWireCommand(wire, header));

		Assert.Equal(new EntityPosition(4, 5), command.Position);
		Assert.Equal(6, command.Kind);
		Assert.Equal(TrapPhase.Triggered, command.Phase);
		Assert.Equal(2, command.Extra);
		Assert.Equal(1234L, command.TransitionedAtMs);
	}

	[Fact]
	public void Apply_RunEntityBatch_ReplaysFactsOnGuestKernel()
	{
		var source = new GameStateKernel(Epoch);
		var batch = RecordHealth(source, 1, new EntityPosition(5, 6), 99f).Batch!;

		var guest = new GameStateKernel(Epoch);
		Assert.True(guest.Apply(batch).Success);

		var health = Assert.Single(guest.QueryWorldEntities()!.BuildingHealth);
		Assert.Equal(99f, health.Health);
	}

	[Fact]
	public void WireBatchRoundTrip_PreservesTrapConsumedEvent()
	{
		var source = new GameStateKernel(Epoch);
		var batch = RecordTrap(source, 1, new EntityPosition(2, 3), 4, 5, 600).Batch!;

		var restored = KernelWireMapper.FromWireBatch(KernelWireMapper.ToWireBatch(batch), Epoch);

		var @event = Assert.IsType<TrapConsumedEvent>(Assert.Single(restored.Events));
		Assert.Equal(new EntityPosition(2, 3), @event.Position);
		Assert.Equal(4, @event.Kind);
		Assert.Equal(5, @event.Extra);
		Assert.Equal(600L, @event.TriggeredAtMs);
	}

	[Fact]
	public void CheckpointSplitAssemble_RoundTripsWorldEntityState()
	{
		var kernel = new GameStateKernel(Epoch);
		Assert.True(RecordTrap(kernel, 1, new EntityPosition(1, 2), 1, 3, 10).IsAccepted);
		Assert.True(RecordHealth(kernel, 2, new EntityPosition(4, 5), 8f).IsAccepted);
		Assert.True(RecordOpened(kernel, 3, Crate).IsAccepted);
		Assert.True(RecordTrapState(kernel, 4, new EntityPosition(9, 10), 11, TrapPhase.Warning, 4, 500).IsAccepted);
		Assert.True(RecordStructure(kernel, 5, "casualties_unknown:biocontainer", 12, 34).IsAccepted);

		var restored = WireCheckpointAssembler.Assemble(WireCheckpointAssembler.Split(kernel.CreateCheckpoint()));

		var state = restored.WorldEntities;
		Assert.NotNull(state);
		Assert.Single(state!.Consumptions);
		Assert.Single(state.BuildingHealth);
		Assert.Equal(Crate, Assert.Single(state.OpenedEntities).Position);
		Assert.Single(state.TrapStates);
		Assert.Equal(TrapPhase.Warning, state.TrapStates[0].Phase);
		Assert.Equal(new PlacedNativeStructureFact("casualties_unknown:biocontainer", 12, 34, Host.Value), Assert.Single(state.PlacedNativeStructures));
	}

	[Fact]
	public void SaveLoad_RoundTripsWorldEntityState()
	{
		var path = Path.Combine(TestScratch.Root, $"cuo-world-entities-{Guid.NewGuid():N}.bin");
		try
		{
			var kernel = new GameStateKernel(Epoch);
			Assert.True(RecordTrap(kernel, 1, new EntityPosition(1, 2), 1, 3, 10).IsAccepted);
			Assert.True(RecordHealth(kernel, 2, new EntityPosition(4, 5), 8f).IsAccepted);
			var mount = EntityPosition.FromPlacement(7.125f, 8.5f) with { PrefabId = "medcrate" };
			Assert.True(RecordOpened(kernel, 3, mount).IsAccepted);
			Assert.True(RecordTrapState(kernel, 4, new EntityPosition(9, 10), 11, TrapPhase.Cooldown, 5, 600).IsAccepted);
			Assert.True(RecordStructure(kernel, 5, "casualties_unknown:biocontainer", 12, 34).IsAccepted);

			var loaded = WorldArchiveRoundTrip.ThroughArchive(kernel.CreateCheckpoint());

			var state = loaded.WorldEntities;
			Assert.NotNull(state);
			Assert.Single(state!.Consumptions);
			Assert.Single(state.BuildingHealth);
			Assert.Equal(mount, Assert.Single(state.OpenedEntities).Position);
			Assert.Single(state.TrapStates);
			Assert.Equal(TrapPhase.Cooldown, state.TrapStates[0].Phase);
			Assert.Equal(new PlacedNativeStructureFact("casualties_unknown:biocontainer", 12, 34, Host.Value), Assert.Single(state.PlacedNativeStructures));
		}
		finally
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
	}

	[Fact]
	public void PlacedStructureChildState_RoundTripsThroughWorldArchive()
	{
		var kernel = new GameStateKernel(Epoch);
		var damagedChild = new EntityPosition(12, 34)
		{
			PrefabId = "cuo-structure-child/BioContainer#2",
			CreatorId = Host.Value,
			CreationSequence = 3,
		};
		var openedChild = damagedChild with
		{
			X = 15,
			PrefabId = "cuo-structure-child/BioContainer#4",
			CreationSequence = 5,
		};
		Assert.True(RecordHealth(kernel, 1, damagedChild, 7.5f).IsAccepted);
		Assert.True(RecordOpened(kernel, 2, openedChild).IsAccepted);
		Assert.True(RecordTrapState(kernel, 3, damagedChild, 11, TrapPhase.Cooldown, 0, 1000).IsAccepted);
		Assert.True(RecordStructure(kernel, 4, "casualties_unknown:biocontainer", 12, 34).IsAccepted);

		var loaded = WorldArchiveRoundTrip.ThroughArchive(kernel.CreateCheckpoint());
		var state = loaded.WorldEntities;
		Assert.NotNull(state);
		Assert.Equal(new BuildingEntityHealthFact(damagedChild, 7.5f), Assert.Single(state!.BuildingHealth));
		Assert.Equal(openedChild, Assert.Single(state.OpenedEntities).Position);
		Assert.Equal(damagedChild, Assert.Single(state.TrapStates).Position);
		Assert.Equal(new PlacedNativeStructureFact("casualties_unknown:biocontainer", 12, 34, Host.Value), Assert.Single(state.PlacedNativeStructures));
	}

	private static Decision RecordTrap(GameStateKernel kernel, ulong op, EntityPosition position, int kind, byte extra, long triggeredAtMs) =>
		kernel.Execute(
			new RecordTrapConsumedCommand(new OperationId(op), Host, Epoch, AuthorityKind.HostOnly, position, kind, extra, triggeredAtMs),
			new CommandContext(Epoch, Host));

	private static Decision RecordHealth(GameStateKernel kernel, ulong op, EntityPosition position, float health) =>
		kernel.Execute(
			new RecordBuildingEntityHealthCommand(new OperationId(op), Host, Epoch, AuthorityKind.HostOnly, position, health),
			new CommandContext(Epoch, Host));

	private static Decision RecordOpened(GameStateKernel kernel, ulong op, EntityPosition position) =>
		kernel.Execute(
			new RecordOpenedEntityCommand(new OperationId(op), Host, Epoch, AuthorityKind.HostOnly, position),
			new CommandContext(Epoch, Host));

	private static Decision RecordTrapState(GameStateKernel kernel, ulong op, EntityPosition position, int kind, TrapPhase phase, byte extra, long ms) =>
		kernel.Execute(
			new RecordTrapStateCommand(new OperationId(op), Host, Epoch, AuthorityKind.HostOnly, position, kind, phase, extra, ms),
			new CommandContext(Epoch, Host));

	private static Decision RecordStructure(GameStateKernel kernel, ulong op, string id, int originX, int originY) =>
		kernel.Execute(
			new RecordPlacedNativeStructureCommand(new OperationId(op), Host, Epoch, AuthorityKind.HostOnly, id, originX, originY),
			new CommandContext(Epoch, Host));
}
