using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Kernel;

namespace CasualtiesUnknownOnline.GameState.Domains.World;

/// <summary>
/// World/Run/Epoch domain module. It owns the run baseline (identity, random
/// stream state, world-defining fields and typed run settings) and the terminal
/// separation between "no run", "run started", and "layer advanced". Reducers
/// are deterministic and never read ambient state.
/// </summary>
internal sealed class WorldDomainModule : IDomainModule
{
	public bool CanHandle(GameCommand command) => command is StartRunCommand or AdvanceLayerCommand or DecideRunEndingCommand
		or DecideLayerModifierCommand or ChangeLayerModifierCommand or ActivateMercenaryRunCommand;

	public bool CanReduce(GameEvent @event) => @event is RunEvent;

	public DomainDecision Decide(GameCommand command, KernelReadModel state, CommandContext context) =>
		command switch
		{
			StartRunCommand start => DecideStartRun(start, state),
			AdvanceLayerCommand advance => DecideAdvanceLayer(advance, state),
			DecideRunEndingCommand ending => DecideEnding(ending, state, context),
			DecideLayerModifierCommand draw => DecideModifier(draw, state, context),
			ChangeLayerModifierCommand update => ChangeModifier(update, state, context),
			ActivateMercenaryRunCommand merc => ActivateMercenary(merc, state, context),
			_ => DomainDecision.Reject(RejectionReason.UnknownCommand, $"unknown world command {command.GetType().Name}"),
		};

	public void Reduce(GameEvent @event, MutableKernelState state)
	{
		switch (@event)
		{
			case RunStartedEvent started:
				state.SetRun(started.Run);
				break;
			case RunAdvancedEvent advanced:
				state.SetRun(advanced.Run);
				break;
			case RunEndingDecidedEvent ending:
				state.SetRun(ending.Run);
				break;
			case LayerModifierDecidedEvent modifier:
				state.SetRun(modifier.Run);
				break;
			case MercenaryRunActivatedEvent activated:
				state.SetRun(activated.Run);
				break;
			default:
				throw new InvalidOperationException($"unknown world event {@event.GetType().Name}");
		}
	}

	public void AssertInvariants(KernelReadModel state)
	{
		if (state.Run is not { } run)
		{
			return;
		}

		if (run.RandomState is null || run.RandomState.Length == 0)
		{
			throw new InvalidOperationException("run must carry a non-empty Random.state baseline");
		}

		if (!run.Seed.Supported)
		{
			throw new InvalidOperationException("unsupported world generation version or season");
		}

		if (run.LayerIndex < 0)
		{
			throw new InvalidOperationException($"run {run.RunId} has negative layer index {run.LayerIndex}");
		}

		if (!run.HasValidDecisions)
		{
			throw new InvalidOperationException("the modifier or scanner decision does not fit this layer");
		}

		if (run.RunSettings is not null)
		{
			var keys = new HashSet<string>(StringComparer.Ordinal);
			foreach (var setting in run.RunSettings)
			{
				if (!keys.Add(setting.Key))
				{
					throw new InvalidOperationException($"run {run.RunId} contains duplicate setting '{setting.Key}'");
				}
			}
		}

		// The two rarity multipliers are world-generation INPUTS: the layer's loot and
		// trap distribution are scaled by them, so a non-finite value is not a value
		// the game could have produced and must never shape a layer. This assertion
		// covers the two paths that go through a domain module — the host's own capture
		// (the command path rejects the baseline with RejectionReason.InvariantViolation)
		// and the guest's wire checkpoint (the batch fails to apply) — both by name,
		// instead of committing a run no peer can generate from. The RESTORE family does
		// not pass through here at all and is refused at its own seam, before the store
		// is replaced (GameStateKernel.Restore).
		if (!RunRarityMultipliers.IsWellFormed(run.LootRarityMultiplier) || !RunRarityMultipliers.IsWellFormed(run.TrapRarityMultiplier))
		{
			throw new InvalidOperationException(
				$"run {run.RunId} carries a non-finite rarity multiplier (loot {run.LootRarityMultiplier}, trap {run.TrapRarityMultiplier})");
		}
	}

	private static DomainDecision DecideStartRun(StartRunCommand command, KernelReadModel state)
	{
		if (state.Run is not null)
		{
			return DomainDecision.Reject(RejectionReason.Conflict,
				$"run {state.Run.RunId} already started; a run can start once per kernel epoch");
		}

		return DomainDecision.Accept(new RunStartedEvent(command.Run));
	}

	private static DomainDecision DecideAdvanceLayer(AdvanceLayerCommand command, KernelReadModel state)
	{
		if (state.Run is null)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate,
				"cannot advance a layer before a run has started");
		}

		var run = command.Run with
		{
			// A layer advance carries the surface decision forward. It cannot
			// create or rewrite the personal route roster on its own.
			Ending = state.Run.Ending,
			Seed = state.Run.Seed,
			SkySample = state.Run.SkySample,
			MercenaryEndingPlayers = state.Run.MercenaryEndingPlayers,
			IsMercRun = state.Run.MercenaryActive || command.Run.IsMercRun,
			MercenaryActivator = null,
			Modifier = null,
			ModifierChanges = [],
		};
		return DomainDecision.Accept(new RunAdvancedEvent(run));
	}

	private static DomainDecision ChangeModifier(ChangeLayerModifierCommand command, KernelReadModel state, CommandContext context)
	{
		if (command.Actor != context.Actor)
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized, "only the host may change a layer effect");
		}
		var change = command.Change;
		if (state.Run is not { } run || command.LayerIndex != run.LayerIndex || change.Revision != run.ModifierRevision + 1
			|| change.Enabled == LayerModifierChange.Active(run, change.Index))
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "modifier decision no longer applies to this layer");
		}
		var remaining = run.ModifierChanges.Where(c => LayerModifierChange.Group(c.Index) != LayerModifierChange.Group(change.Index));
		var next = run with { ModifierChanges = [.. remaining, change] };
		if (!next.HasValidDecisions)
		{
			return DomainDecision.Reject(RejectionReason.InvariantViolation, "invalid layer modifier change");
		}
		return DomainDecision.Accept(new LayerModifierDecidedEvent(next));
	}

	private static DomainDecision DecideModifier(DecideLayerModifierCommand command, KernelReadModel state, CommandContext context)
	{
		if (command.Actor != context.Actor)
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized, "only the generating host can decide the modifier");
		}
		if (state.Run is not { } run || command.LayerIndex != run.LayerIndex || run.Modifier is not null)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "the layer is absent, superseded or already decided");
		}
		if (!command.Draw.Fits(run))
		{
			return DomainDecision.Reject(RejectionReason.InvariantViolation, "invalid modifier draw for this layer");
		}

		return DomainDecision.Accept(new LayerModifierDecidedEvent(run with { Modifier = command.Draw }));
	}

	private static DomainDecision ActivateMercenary(ActivateMercenaryRunCommand command, KernelReadModel state, CommandContext context)
	{
		if (state.Run is not { } run || run.LayerIndex != command.LayerIndex || !run.MayActivateMercenary || run.Ending != RunEnding.None)
		{
			return DomainDecision.Reject(RejectionReason.InvalidTransition, "the scanner cannot start a route on this layer");
		}
		if (run.MercenaryActive)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, "the mercenary route has already started");
		}
		var solo = command.Authority == AuthorityKind.HostOnly && command.ScannerId == 0;
		if (command.Actor != context.Actor || (!solo && (command.Actor.Value == 0 || command.ScannerId == 0
			|| state.FindItem(command.ScannerId) is not { Identity.DefinitionId: "nanotechscanner" } scanner
			|| (ItemLocationChain.HolderOf(scanner, state.FindItem) != command.Actor.Value && !ItemLocationChain.IsWorldRooted(scanner, state.FindItem)))))
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized, "the scanner must be in the world or carried by the actor");
		}

		return DomainDecision.Accept(new MercenaryRunActivatedEvent(run with { MercenaryActivator = command.Actor.Value }));
	}

	private static DomainDecision DecideEnding(DecideRunEndingCommand command, KernelReadModel state, CommandContext context)
	{
		if (command.Actor != context.Actor)
		{
			return DomainDecision.Reject(RejectionReason.NotAuthorized, "the ending choice must come from the host executing the command");
		}

		if (state.Run is not { } run)
		{
			return DomainDecision.Reject(RejectionReason.UnknownAggregate, "cannot choose an ending before the run starts");
		}

		if (command.Ending is not (RunEnding.SurfaceBreach or RunEnding.Merc)
			|| command.MercenaryEndingPlayers is null
			|| command.MercenaryEndingPlayers.Any(id => id == 0)
			|| !command.MercenaryEndingPlayers.SequenceEqual(command.MercenaryEndingPlayers.Distinct().OrderBy(id => id))
			|| ((command.Ending == RunEnding.Merc) != (command.MercenaryEndingPlayers.Count != 0)))
		{
			return DomainDecision.Reject(RejectionReason.InvariantViolation, "the surface route and sorted Merc player identities must agree");
		}

		if (run.Ending != RunEnding.None)
		{
			return DomainDecision.Reject(RejectionReason.Conflict, $"run {run.RunId} already chose {run.Ending}");
		}

		return DomainDecision.Accept(new RunEndingDecidedEvent(run with
		{
			Ending = command.Ending,
			MercenaryEndingPlayers = [.. command.MercenaryEndingPlayers],
		}));
	}
}
