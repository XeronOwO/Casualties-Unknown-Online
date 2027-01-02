using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.GameState.Kernel;

namespace CasualtiesUnknownOnline.GameState;

/// <summary>
/// Minimal deterministic kernel. It routes commands to domain modules, creates
/// a working copy, reduces event drafts, validates invariants, assigns the
/// global revision, and atomically swaps the store.
/// </summary>
public sealed class GameStateKernel(RunEpoch runEpoch) : IGameStateKernel
{
	private readonly GameStateStore _store = new(runEpoch);
	private readonly IReadOnlyList<IDomainModule> _modules = [new ItemDomainModule(), new WorldDomainModule(), new WorldEntityDomainModule(), new PlayerDomainModule(), new EnemyDomainModule(), new FluidDomainModule()];

	/// <summary>The authoritative run epoch. It follows the store, so a restored checkpoint re-identifies the run.</summary>
	public RunEpoch RunEpoch => _store.RunEpoch;

	public ulong GlobalRevision => _store.GlobalRevision;

	public bool TryGetCommitted(OperationId operation, out CommittedBatch batch) => _store.Operations.TryGet(operation, out batch);

	public Decision Execute(GameCommand command, CommandContext context)
	{
		if (command.RunEpoch != _store.RunEpoch || context.RunEpoch != _store.RunEpoch)
		{
			return Decision.Rejected(Rejection.Of(RejectionReason.WrongEpoch,
				$"command epoch {command.RunEpoch.Value} does not match kernel epoch {_store.RunEpoch.Value}"));
		}

		if (_store.Operations.TryGet(command.OperationId, out var original))
		{
			return original.Actor == command.Actor ? Decision.Accepted(original)
				: Decision.Rejected(Rejection.Of(RejectionReason.Conflict, "operation belongs to another actor"));
		}

		if (command is CompositeGameCommand composite)
		{
			return ExecuteComposite(composite, context);
		}

		var module = _modules.FirstOrDefault(m => m.CanHandle(command));
		if (module is null)
		{
			return Decision.Rejected(Rejection.Of(RejectionReason.UnknownCommand,
				$"no domain module handles {command.GetType().Name}"));
		}

		var decision = module.Decide(command, new KernelReadModel(_store.RunEpoch, _store.GlobalRevision, _store.Items, _store.Run, _store.WorldEntities, _store.Players, _store.Enemies, _store.Fluids), context);
		if (!decision.Accepted)
		{
			return Decision.Rejected(decision.Rejection!);
		}

		var working = _store.CreateWorkingCopy();
		foreach (var @event in decision.Events)
		{
			module.Reduce(@event, working);
		}

		try
		{
			module.AssertInvariants(new KernelReadModel(working.RunEpoch, working.GlobalRevision, working.Items, working.Run, working.WorldEntities, working.Players, working.Enemies, working.Fluids));
		}
		catch (InvalidOperationException e)
		{
			return Decision.Rejected(Rejection.Of(RejectionReason.InvariantViolation, e.Message));
		}

		working.GlobalRevision = _store.GlobalRevision + 1;
		var batch = new CommittedBatch(
			command.OperationId,
			working.GlobalRevision,
			command.Actor,
			command.Authority,
			command.RunEpoch,
			command.Preconditions,
			[.. decision.Events]);

		_store.ReplaceWith(working);
		_store.Operations.Add(command.OperationId, batch);
		return Decision.Accepted(batch);
	}

	private Decision ExecuteComposite(CompositeGameCommand command, CommandContext context)
	{
		var events = new List<GameEvent>();
		var working = _store.CreateWorkingCopy();

		foreach (var inner in command.Commands)
		{
			var module = _modules.FirstOrDefault(m => m.CanHandle(inner));
			if (module is null)
			{
				return Decision.Rejected(Rejection.Of(RejectionReason.UnknownCommand,
					$"no domain module handles inner command {inner.GetType().Name}"));
			}

			var readModel = new KernelReadModel(
				working.RunEpoch,
				working.GlobalRevision,
				working.Items,
				working.Run,
				working.WorldEntities,
				working.Players,
				working.Enemies,
				working.Fluids);

			var decision = module.Decide(inner, readModel, context);
			if (!decision.Accepted)
			{
				return Decision.Rejected(decision.Rejection!);
			}

			foreach (var @event in decision.Events)
			{
				var reducer = _modules.FirstOrDefault(m => m.CanReduce(@event));
				if (reducer is null)
				{
					return Decision.Rejected(Rejection.Of(RejectionReason.UnknownCommand,
						$"no domain module reduces composite event {@event.GetType().Name}"));
				}

				reducer.Reduce(@event, working);
				events.Add(@event);
			}
		}

		try
		{
			foreach (var module in _modules)
			{
				module.AssertInvariants(new KernelReadModel(
					working.RunEpoch,
					working.GlobalRevision,
					working.Items,
					working.Run,
					working.WorldEntities,
					working.Players,
					working.Enemies,
					working.Fluids));
			}
		}
		catch (InvalidOperationException e)
		{
			return Decision.Rejected(Rejection.Of(RejectionReason.InvariantViolation, e.Message));
		}

		working.GlobalRevision = _store.GlobalRevision + 1;
		var batch = new CommittedBatch(
			command.OperationId,
			working.GlobalRevision,
			command.Actor,
			command.Authority,
			command.RunEpoch,
			command.Preconditions,
			events);
		_store.ReplaceWith(working);
		_store.Operations.Add(command.OperationId, batch);
		return Decision.Accepted(batch);
	}

	public ApplyResult Apply(CommittedBatch batch)
	{
		if (batch.RunEpoch != _store.RunEpoch)
		{
			return ApplyResult.Failed($"batch epoch {batch.RunEpoch.Value} does not match kernel epoch {_store.RunEpoch.Value}");
		}

		if (batch.GlobalRevision <= _store.GlobalRevision)
		{
			return ApplyResult.Ok();
		}
		if (_store.Operations.TryGet(batch.OperationId, out _))
		{
			return ApplyResult.Failed("the same operation cannot occupy a later revision");
		}

		var working = _store.CreateWorkingCopy();
		foreach (var @event in batch.Events)
		{
			var module = _modules.FirstOrDefault(m => m.CanReduce(@event));
			if (module is null)
			{
				return ApplyResult.Failed($"no domain module reduces {@event.GetType().Name}");
			}

			module.Reduce(@event, working);
		}

		try
		{
			foreach (var module in _modules)
			{
				module.AssertInvariants(new KernelReadModel(working.RunEpoch, working.GlobalRevision, working.Items, working.Run, working.WorldEntities, working.Players, working.Enemies, working.Fluids));
			}
		}
		catch (InvalidOperationException e)
		{
			return ApplyResult.Failed(e.Message);
		}

		working.GlobalRevision = batch.GlobalRevision;
		_store.ReplaceWith(working);
		_store.Operations.Add(batch.OperationId, batch);
		return ApplyResult.Ok();
	}

	public GameCheckpoint CreateCheckpoint() => _store.CreateCheckpoint();

	public RestoreResult Restore(GameCheckpoint checkpoint)
	{
		// The restore family does not pass through Execute, so it does not meet the domain
		// invariants either — and it is a THIRD producer of the kernel run baseline: the archive
		// decode and the wire checkpoint both hand their whole checkpoint to THIS method. A run a
		// peer could not have generated (a non-finite rarity multiplier) is refused BEFORE the
		// store is replaced, so a poisoned baseline can never be projected into the params other
		// peers generate their layer from.
		if (checkpoint.Run is { } run
			&& (!RunRarityMultipliers.IsWellFormed(run.LootRarityMultiplier) || !RunRarityMultipliers.IsWellFormed(run.TrapRarityMultiplier)))
		{
			return RestoreResult.Failed(
				$"checkpoint carries a non-finite rarity multiplier (loot {run.LootRarityMultiplier}, trap {run.TrapRarityMultiplier})");
		}

		if (checkpoint.Run is { Seed.Supported: false })
		{
			return RestoreResult.Failed("checkpoint needs a different world generation version or season");
		}

		if (checkpoint.Run is { HasValidDecisions: false })
		{
			return RestoreResult.Failed("checkpoint decisions do not belong to the recorded layer");
		}

		HashSet<BatterySocket>? sockets = null;
		foreach (var item in checkpoint.Items)
		{
			if (!BatterySocket.TryClaim(item.Location, ref sockets))
			{
				return RestoreResult.Failed($"checkpoint item {item.Identity.InstanceId} has an invalid or duplicate charger slot");
			}
		}

		_store.Restore(checkpoint);
		return RestoreResult.Ok();
	}

	public IReadOnlyDictionary<ulong, ItemState> QueryItems() => _store.Items;

	public ItemState? FindItem(ulong instanceId) =>
		_store.Items.TryGetValue(instanceId, out var item) ? item : null;

	public RunState? QueryRun() => _store.Run;

	public WorldEntityState? QueryWorldEntities() => _store.WorldEntities;

	public PlayerStateTable? QueryPlayers() => _store.Players;

	public EnemyStateTable? QueryEnemies() => _store.Enemies;

	public FluidStateTable? QueryFluids() => _store.Fluids;
}
