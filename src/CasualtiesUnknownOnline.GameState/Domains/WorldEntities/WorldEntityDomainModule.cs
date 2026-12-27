using System;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Kernel;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.GameState.Domains.WorldEntities;

/// <summary>
/// WorldEntities domain module: one-shot trap consumptions, building-entity
/// health, opened lockable entities, trap states, and placed native structures.
/// Openables retain their exact building identity.
/// </summary>
internal sealed class WorldEntityDomainModule : IDomainModule
{
	private const int MaxBuildingHealth = 4096;

	public bool CanHandle(GameCommand command) =>
		command is RecordTrapConsumedCommand
			or RecordBuildingEntityHealthCommand
			or RecordOpenedEntityCommand
			or RecordTrapStateCommand
			or RecordPlacedNativeStructureCommand
			or ResetWorldEntitiesCommand;

	public bool CanReduce(GameEvent @event) => @event is WorldEntityEvent;

	public DomainDecision Decide(GameCommand command, KernelReadModel state, CommandContext context) =>
		command switch
		{
			RecordTrapConsumedCommand c => DecideRecordTrap(c, state),
			RecordBuildingEntityHealthCommand c => DecideRecordHealth(c, state),
			RecordOpenedEntityCommand c => DecideRecordOpened(c, state),
			RecordTrapStateCommand c => DecideRecordTrapState(c, state),
			RecordPlacedNativeStructureCommand c => DecideRecordPlacedNativeStructure(c, state),
			ResetWorldEntitiesCommand => DomainDecision.Accept(new WorldEntitiesResetEvent()),
			_ => DomainDecision.Reject(RejectionReason.UnknownCommand, $"unknown world-entity command {command.GetType().Name}"),
		};

	private static DomainDecision DecideRecordTrap(RecordTrapConsumedCommand command, KernelReadModel state)
	{
		var entities = state.WorldEntities ?? WorldEntityState.Empty;
		if (!entities.CanConsume(command.Position, command.Kind))
		{
			return DomainDecision.Reject(RejectionReason.Conflict, entities.HasConsumption(command.Position, command.Kind)
				? "one-shot mechanism already consumed" : "trap consumption table is full");
		}

		if (command.Exchange is { } swap && (!swap.IsValid() || command.Position.Placement is null || !command.Position.IsExact()))
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "invalid crystal exchange");
		}

		return DomainDecision.Accept(new TrapConsumedEvent(command.Position, command.Kind, command.Extra, command.TriggeredAtMs)
		{ Exchange = command.Exchange });
	}

	private static DomainDecision DecideRecordHealth(RecordBuildingEntityHealthCommand command, KernelReadModel state)
	{
		// Physical health becomes a kernel fact HERE, and the game does not floor
		// it: an explosion keeps subtracting from an entity that already died (batch
		// 20261019-a read -751.9034 for the trap the applier had just destroyed and
		// -900.2673 for one its blast damaged). The kernel's fact is "current health,
		// 0 = destroyed", so the reading is floored at 0 — once, for EVERY reporter:
		// the trap composite's destroyed-trap reading, the blast scope's entries and
		// the direct damage report all construct this one command. A NaN or a
		// POSITIVE infinity is still refused by the fact invariant: neither is a
		// physical reading, and the floor must not turn a broken float into a
		// valid-looking fact. A NEGATIVE infinity is below zero like any destroyed
		// reading and floors to 0 with the rest.
		var health = Math.Max(0f, command.Health);
		var entities = state.WorldEntities ?? WorldEntityState.Empty;
		var current = entities.BuildingHealth.FirstOrDefault(h => h.Position == command.Position);
		if ((current is not null && current.Health <= 0f && health > 0f)
			|| entities.OpenedEntities.Any(o => o.Position == command.Position))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition,
				"destroyed building entity cannot accept damage or be revived by a health report");
		}

		if (current is null && entities.BuildingHealth.Count >= MaxBuildingHealth)
		{
			return DomainDecision.Reject(RejectionReason.Conflict,
				"building-entity health table is full");
		}

		return DomainDecision.Accept(new BuildingEntityHealthUpdatedEvent(command.Position, health));
	}

	private static DomainDecision DecideRecordOpened(RecordOpenedEntityCommand command, KernelReadModel state)
	{
		var entities = state.WorldEntities ?? WorldEntityState.Empty;
		if (!entities.CanOpen(command.Position))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "open requires a distinct live building");
		}

		return DomainDecision.Accept(new OpenedEntityEvent(command.Position));
	}

	private static DomainDecision DecideRecordTrapState(RecordTrapStateCommand command, KernelReadModel state)
	{
		var entities = state.WorldEntities ?? WorldEntityState.Empty;
		var current = entities.TrapStates.FirstOrDefault(s => s.Position == command.Position && s.Kind == command.Kind);
		if (current is not null && command.RequiresAbsentFact)
		{
			return DomainDecision.Reject(RejectionReason.Conflict,
				$"trap {command.Kind} at ({command.Position.X},{command.Position.Y}) already has its first state");
		}

		var phase = command.Phase;
		var paid = current?.PaidAmount ?? 0f;
		if (command.Payment is { } payment)
		{
			var previous = paid;
			paid += payment.Contribution;
			if (!command.Position.IsExact() || command.Extra != 0 || current?.Phase == TrapPhase.Disabled
				|| !(previous < payment.Target && paid > previous) || !float.IsFinite(payment.Target) || !float.IsFinite(paid))
			{
				return DomainDecision.Reject(RejectionReason.InvalidTransition, "invalid payment or already paid in full");
			}

			phase = paid >= payment.Target ? TrapPhase.Disabled : TrapPhase.Triggered;
		}
		else if (paid > 0f)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "a paid mechanism requires a payment");
		}

		if (current is not null && !WorldEntityState.Allows(current.Phase, phase))
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition,
				$"trap {command.Kind} at ({command.Position.X},{command.Position.Y}) cannot transition from {current.Phase} to {phase}");
		}

		if (current is null && !entities.HasStateCapacity)
		{
			return DomainDecision.Reject(RejectionReason.Conflict,
				"trap state table is full");
		}

		return DomainDecision.Accept(new TrapStateChangedEvent(
			command.Position,
			command.Kind,
			phase,
			command.Extra,
			command.TransitionedAtMs)
		{ PaidAmount = paid });
	}

	private static DomainDecision DecideRecordPlacedNativeStructure(RecordPlacedNativeStructureCommand command, KernelReadModel state)
	{
		var fact = new PlacedNativeStructureFact(command.StructureId, command.OriginX, command.OriginY, command.Actor.Value);
		var entities = state.WorldEntities ?? WorldEntityState.Empty;
		if (!entities.CanRecordNativeStructure(fact))
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "native-structure placement table is full or the structure id is invalid");
		}

		return DomainDecision.Accept(new PlacedNativeStructureEvent(fact));
	}

	public void Reduce(GameEvent @event, MutableKernelState state)
	{
		var current = state.WorldEntities ?? WorldEntityState.Empty;
		state.WorldEntities = @event switch
		{
			TrapConsumedEvent consumed => current.WithConsumption(new TrapConsumptionFact(
				consumed.Position,
				consumed.Kind,
				consumed.Extra,
				consumed.TriggeredAtMs)
			{ Exchange = consumed.Exchange }),
			BuildingEntityHealthUpdatedEvent health => current.WithBuildingHealth(new BuildingEntityHealthFact(
				health.Position,
				health.Health)),
			OpenedEntityEvent opened => current.WithOpened(new OpenedEntityFact(opened.Position)),
			TrapStateChangedEvent trapState => current.WithTrapState(new TrapStateFact(
				trapState.Position,
				trapState.Kind,
				trapState.Phase,
				trapState.Extra,
				trapState.TransitionedAtMs)
			{ PaidAmount = trapState.PaidAmount }),
			PlacedNativeStructureEvent structure => current.WithPlacedNativeStructure(structure.Structure),
			WorldEntitiesResetEvent => WorldEntityState.Empty,
			_ => throw new InvalidOperationException($"unknown world-entity event {@event.GetType().Name}"),
		};
	}

	public void AssertInvariants(KernelReadModel state)
	{
		if (state.WorldEntities is not { } entities)
		{
			return;
		}

		foreach (var consumption in entities.Consumptions)
		{
			if (consumption.Exchange is { } swap && (!swap.IsValid() || consumption.Position.Placement is null || !consumption.Position.IsExact()))
			{
				throw new InvalidOperationException("Invalid crystal exchange in trap consumption.");
			}
			if (consumption.Kind <= 0)
			{
				throw new InvalidOperationException($"trap consumption at ({consumption.Position.X},{consumption.Position.Y}) has invalid kind {consumption.Kind}");
			}
		}

		foreach (var health in entities.BuildingHealth)
		{
			if (float.IsNaN(health.Health) || float.IsInfinity(health.Health) || health.Health < 0f)
			{
				throw new InvalidOperationException($"building entity at ({health.Position.X},{health.Position.Y}) has invalid health {health.Health}");
			}
		}

		if (entities.PlacedNativeStructures.Count > WorldEntityState.MaxPlacedNativeStructures
			|| entities.PlacedNativeStructures.Any(fact => string.IsNullOrWhiteSpace(fact.StructureId) || fact.CreatorSteamId == 0)
			|| entities.PlacedNativeStructures
				.Select(fact => (fact.StructureId, fact.OriginX, fact.OriginY))
				.Distinct()
				.Count() != entities.PlacedNativeStructures.Count)
		{
			throw new InvalidOperationException("The native-structure placement table has invalid or duplicate rows.");
		}

		var states = new HashSet<(EntityPosition Position, int Kind)>();
		foreach (var trapState in entities.TrapStates)
		{
			if (!float.IsFinite(trapState.PaidAmount) || trapState.PaidAmount < 0f
				|| (trapState.PaidAmount > 0f && (!trapState.Position.IsExact() || trapState.Extra != 0
					|| trapState.Phase is not (TrapPhase.Triggered or TrapPhase.Disabled))))
			{
				throw new InvalidOperationException($"trap {trapState.Kind} has invalid paid amount {trapState.PaidAmount}");
			}

			if (trapState.Kind <= 0)
			{
				throw new InvalidOperationException($"trap state at ({trapState.Position.X},{trapState.Position.Y}) has invalid kind {trapState.Kind}");
			}

			if (!Enum.IsDefined(typeof(TrapPhase), trapState.Phase))
			{
				throw new InvalidOperationException($"trap state at ({trapState.Position.X},{trapState.Position.Y}) has invalid phase {trapState.Phase}");
			}

			if (!states.Add((trapState.Position, trapState.Kind)))
			{
				throw new InvalidOperationException($"trap state at ({trapState.Position.X},{trapState.Position.Y}) kind {trapState.Kind} appears more than once");
			}
		}
	}
}
