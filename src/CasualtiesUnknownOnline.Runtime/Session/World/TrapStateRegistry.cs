using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// Kernel-backed trap state-machine projection. Host-side trap edges are
/// mapped through <see cref="TrapStateProfiles"/> and committed as
/// <see cref="RecordTrapStateCommand"/> batches; guests rebuild the same facts
/// from kernel checkpoints/batches.
/// </summary>
public sealed class TrapStateRegistry(
	ISessionControl session,
	ItemKernelAuthority kernelAuthority,
	ITimeSource time,
	ILogger<TrapStateRegistry> log)
{
	private readonly ISessionControl _session = session;
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;
	private readonly ITimeSource _time = time;
	private readonly ILogger<TrapStateRegistry> _log = log;

	internal bool AlreadyConsumed(EntityEventKind kind, EntityPosition cell) =>
		_session.Role == SessionRole.Host && EntityEventProfiles.IsOneShotConsumption(kind)
		&& _kernelAuthority.QueryWorldEntities()?.HasConsumption(cell, (int)kind) == true;

	internal bool CanObserveDestruction(EntityEventKind kind, EntityPosition cell) =>
		_session.Role == SessionRole.Host && TrapStateProfiles.Map(kind) is { } next
		&& (_kernelAuthority.QueryWorldEntities() ?? WorldEntityState.Empty).CanTriggerOnce(cell, (int)kind, next);

	/// <summary>Host only: record a stateful trap edge by committing a kernel command.</summary>
	public void Report(EntityEventKind kind, float x, float y, byte extra)
	{
		if (_session.Role != SessionRole.Host || kind == EntityEventKind.FanBladesChanged)
		{
			return;
		}

		var phase = TrapStateProfiles.Map(kind);
		if (phase is null)
		{
			return;
		}

		var command = new RecordTrapStateCommand(
			_kernelAuthority.NextOperationId(),
			new ActorId(_session.LocalSteamId),
			_kernelAuthority.CurrentRunEpoch,
			AuthorityKind.HostOnly,
			EntityEventProfiles.TriggerPosition(kind, x, y),
			(int)kind,
			phase.Value,
			extra,
			_time.NowMs);
		_kernelAuthority.TryExecuteHostCommand(command, _session.LocalSteamId, "record-trap-state", out _, out _);
	}

	/// <summary>
	/// Host only: record one live trap trigger as a single atomic kernel
	/// composite. The composite contains the one-shot consumption (when the
	/// kind is one-shot), the state-machine transition (when the kind has a
	/// phase profile), the trap entity's post-trigger building health (when the
	/// caller supplies a destroyed-health observation), and any additional
	/// explosion-diff building-health entries captured in the same trap scope.
	/// </summary>
	public bool ReportBatch(EntityEventKind kind, float x, float y, byte extra, float? buildingHealth = null, IReadOnlyList<BuildingEntityHealthEntryMsg>? additionalHealth = null, IReadOnlyList<TrapDropEntryMsg>? drops = null, ulong? dropActor = null, RuntimeEntityKeyMsg? creationKey = null, bool exactPlacement = false)
	{
		if (_session.Role != SessionRole.Host || EntityEventProfiles.IsCrystalContact(kind)
			|| kind is ScrapPayment.Kind or EntityEventKind.BatteryInserted or EntityEventKind.GroundGlassConsumed)
		{
			return false;
		}

		// The game keeps subtracting from a destroyed entity, so an explosion's
		// raw readings are routinely below zero; the kernel fact floors them to 0
		// (destroyed). Debug is the right level for a value that is expected on every
		// blast, but the line keeps the fact observable instead of silently rewritten.
		var belowZero = buildingHealth is < 0f ? 1 : 0;
		float? firstNegativeEntry = null;
		if (additionalHealth is not null)
		{
			foreach (var entry in additionalHealth)
			{
				if (entry.Health < 0f)
				{
					belowZero++;
					firstNegativeEntry ??= entry.Health;
				}
			}
		}

		if (belowZero > 0)
		{
			_log.LogDebug("[TrapHealth] the {Kind} batch at ({X:F1},{Y:F1}) carries {Count} physical health reading(s) below zero (trap {TrapHealth}, first entry {EntryHealth}); the kernel fact floors each to 0 (destroyed).",
				kind, x, y, belowZero, buildingHealth, firstNegativeEntry);
		}

		var commands = new List<GameCommand>();
		var position = EntityEventProfiles.TriggerPosition(kind, x, y);
		if (EntityEventProfiles.IsOneShotConsumption(kind))
		{
			commands.Add(new RecordTrapConsumedCommand(
				_kernelAuthority.NextOperationId(),
				new ActorId(_session.LocalSteamId),
				_kernelAuthority.CurrentRunEpoch,
				AuthorityKind.HostOnly,
				position,
				(int)kind,
				extra,
				_time.NowMs));
		}

		var phase = TrapStateProfiles.Map(kind);
		if (phase is not null)
		{
			if (kind == EntityEventKind.FanBladesChanged)
			{
				if (EntityEventProfiles.ReadExactAddress(kind, x, y, exactPlacement, creationKey) is not { } fan
					|| !IsNewBladeBreak(fan, extra, drops))
				{
					return false;
				}
				position = fan;
			}

			commands.Add(new RecordTrapStateCommand(
				_kernelAuthority.NextOperationId(),
				new ActorId(_session.LocalSteamId),
				_kernelAuthority.CurrentRunEpoch,
				AuthorityKind.HostOnly,
				position,
				(int)kind,
				phase.Value,
				extra,
				_time.NowMs));
		}

		if (buildingHealth is { } health)
		{
			commands.Add(new RecordBuildingEntityHealthCommand(
				_kernelAuthority.NextOperationId(),
				new ActorId(_session.LocalSteamId),
				_kernelAuthority.CurrentRunEpoch,
				AuthorityKind.HostOnly,
				EntityPosition.FromWorld(x, y),
				health));
		}

		if (additionalHealth is not null)
		{
			foreach (var entry in additionalHealth)
			{
				commands.Add(new RecordBuildingEntityHealthCommand(
					_kernelAuthority.NextOperationId(),
					new ActorId(_session.LocalSteamId),
					_kernelAuthority.CurrentRunEpoch,
					AuthorityKind.HostOnly,
					entry.Target is { } target
						? KernelDomainWireMapper.FromWireEntityPosition(target)
						: EntityPosition.FromWorld(entry.X, entry.Y),
					entry.Health));
			}
		}

		if (drops is not null)
		{
			BuildingDropClaims.AddSpawns(_kernelAuthority, commands, dropActor ?? _session.LocalSteamId, drops);
		}

		if (commands.Count == 0)
		{
			return true;
		}

		var composite = new CompositeGameCommand(
			_kernelAuthority.NextOperationId(),
			new ActorId(_session.LocalSteamId),
			_kernelAuthority.CurrentRunEpoch,
			AuthorityKind.HostOnly,
			commands);
		// TryExecuteCommand (not TryExecuteHostCommand) so item spawns inside
		// the composite reach the host's external/projection path and are both
		// broadcast and materialized locally.
		return _kernelAuthority.TryExecuteCommand(composite, _session.LocalSteamId, out _, out _);
	}

	internal bool TryUseCrystal(ulong actor, EntityEventKind kind, EntityPosition mount, CrystalExchange? exchange)
	{
		if (_session.Role != SessionRole.Host || actor == 0 || mount.Placement is null || !mount.IsExact()
			|| kind is not (EntityEventKind.CrystalHealingUsed or EntityEventKind.CrystalShySwapped)
			|| (exchange != null && (kind != EntityEventKind.CrystalShySwapped || !exchange.IsValid())) || AlreadyConsumed(kind, mount))
		{
			return false;
		}

		var command = new RecordTrapConsumedCommand(_kernelAuthority.NextOperationId(), new ActorId(actor),
			_kernelAuthority.CurrentRunEpoch, AuthorityKind.HostOnly, mount, (int)kind, 0, _time.NowMs)
		{ Exchange = exchange };
		return _kernelAuthority.TryExecuteCommand(command, actor, out _, out _);
	}

	/// <summary>Only the host chooses the contribution, from the same item revision the composite spends.</summary>
	internal bool TryFeedScrap(ulong payer, EntityPosition address, ulong scrapId, float target)
	{
		if (_session.Role != SessionRole.Host || payer == 0 || scrapId == 0 || !address.IsExact()
			|| _kernelAuthority.FindItem(scrapId) is not { } item
			|| (item.Location.Kind == ItemLocationKind.Contained
				&& _kernelAuthority.FindItem(item.Location.ParentItemId) is not { Location.Kind: ItemLocationKind.Carried }))
		{
			return false;
		}

		var actor = new ActorId(payer);
		var epoch = _kernelAuthority.CurrentRunEpoch;
		var feed = new RecordTrapStateCommand(_kernelAuthority.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
			address, (int)ScrapPayment.Kind, TrapPhase.Triggered, 0, _time.NowMs)
		{ Payment = (item.Data.Condition, target) };
		var spend = new DestroyItemCommand(_kernelAuthority.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
			scrapId, TerminalKind.Consumed, item.Revision)
		{ RequiredCarriedItem = (actor, ScrapPayment.Material) };
		var command = new CompositeGameCommand(_kernelAuthority.NextOperationId(), actor, epoch, AuthorityKind.HostOnly, [feed, spend]);
		return _kernelAuthority.TryExecuteCommand(command, payer, out _, out _);
	}

	/// <summary>Commit one pod repair and its exact carried payment; the batch actor is the payer.</summary>
	public bool TryRepairDrillPod(ulong payer, EntityPosition pod, ulong kit)
	{
		if (_session.Role != SessionRole.Host || payer == 0 || pod.PrefabId != "drillpod"
			|| _kernelAuthority.FindItem(kit) is not { } item)
		{
			return false;
		}

		var actor = new ActorId(payer);
		var epoch = _kernelAuthority.CurrentRunEpoch;
		var repair = new RecordTrapStateCommand(_kernelAuthority.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
			pod, (int)EntityEventKind.DrillPodRepaired, TrapPhase.Triggered, 0, _time.NowMs)
		{ RequiresAbsentFact = true };
		var spend = new DestroyItemCommand(_kernelAuthority.NextOperationId(), actor, epoch, AuthorityKind.HostOnly,
			kit, TerminalKind.Consumed, item.Revision)
		{ RequiredCarriedItem = (actor, "drillrepairkit") };
		var command = new CompositeGameCommand(_kernelAuthority.NextOperationId(), actor, epoch, AuthorityKind.HostOnly, [repair, spend]);
		return _kernelAuthority.TryExecuteCommand(command, payer, out _, out _);
	}

	private bool IsNewBladeBreak(EntityPosition position, byte mask, IReadOnlyList<TrapDropEntryMsg>? drops)
	{
		var broken = _kernelAuthority.QueryWorldEntities()?.TrapStates.FirstOrDefault(state =>
			state.Position == position && state.Kind == (int)EntityEventKind.FanBladesChanged)?.Extra ?? 0;
		return (mask & broken) == broken && (mask ^ broken) is 1 or 2
			&& drops is { Count: 1 } && drops[0].Item.ItemId == "scrapmetal";
	}
}
