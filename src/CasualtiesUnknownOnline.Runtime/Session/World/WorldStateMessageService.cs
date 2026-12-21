using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// World entry, state backfill and block and building messages. Pending block
/// reports live in <see cref="GuestBlockReportBookkeeping"/>. The start gate
/// belongs to <see cref="WorldService"/>.
/// </summary>
internal sealed class WorldStateMessageService(
	ISessionControl session,
	PacketSender sender,
	ILogger<WorldService> log,
	EntityEventChannel eventChannel,
	KernelWorldGenerationSource generations,
	IKernelProtocolControl kernelProtocol,
	PlayerKernelStatusProjection playerStatus,
	INativeWorldFacts? nativeWorldFacts = null) : ISessionReset
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly ILogger<WorldService> _log = log;
	private readonly EntityEventChannel _eventChannel = eventChannel;
	private readonly KernelWorldGenerationSource _generations = generations;
	private readonly IKernelProtocolControl _kernelProtocol = kernelProtocol;
	private readonly INativeWorldFacts? _nativeWorldFacts = nativeWorldFacts;

	/// <summary>The run-baseline identity source this surface stamps its joins and reports with (the facade reads it for report relations).</summary>
	internal KernelWorldGenerationSource Generations => _generations;

	internal LabGuardDoorChannel LabGuardDoors { get; } = new(session, sender, generations);

	internal event Action<CeilingTurretShotMsg>? CeilingTurretShotReceived;

	internal void SendCeilingTurretShot(CeilingTurretShotMsg msg)
	{
		if (_session is { Role: SessionRole.Host, SessionActive: true } && _generations.Stamp() is { } stamp)
		{
			msg.Generation = stamp;
			_session.Broadcast(NetMsg.CeilingTurretShot, msg);
		}
	}

	internal void FireCeilingTurretShotReceived(CeilingTurretShotMsg msg)
	{
		if (_session is { Role: SessionRole.Guest, LocalInWorld: true }
			&& WorldReportGeneration.Relate(_generations.Current, msg.Generation) == WorldGenerationRelation.Current)
		{
			CeilingTurretShotReceived?.Invoke(msg);
		}
	}

	/// <summary>
	/// The host's block difference table and its message family (see
	/// <see cref="BlockStateChannel"/>): the table, its cap and its three sends move
	/// together, so the channel owns them and this surface only delegates.
	/// </summary>
	private BlockStateChannel? _blocks;

	private BlockStateChannel Blocks => _blocks ??= new BlockStateChannel(_session, _sender, _generations, _log);

	/// <summary>Table cap — a fully-mined world would otherwise grow without bound. Internal so the pending-report table's own cap can be asserted against it.</summary>
	internal const int MaxDamagedBlocks = BlockStateChannel.MaxDamagedBlocks;

	private WorldStartParams? _worldParams;
	private bool _freshRunCharacterChoice;

	public WorldStartParams? WorldParams
	{
		get => _session.Role == SessionRole.Guest && _descent?.IsAwaitingBaseline == true ? null : _worldParams;
		set => _worldParams = value;
	}

	/// <summary>
	/// Host: the run/layer clocks the adapter last read off the live world. Null until a
	/// world has been captured — the message is never fabricated from zeros (a zero
	/// clock is a real value a receiver would write onto its own statics).
	/// </summary>
	public RunClockFacts? RunFacts { get; set; }

	public RadiationLineStateMsg? RadiationLineState { get; private set; }

	// ---- World message flow ----

	public event Action<bool, bool>? WorldJoinReceived;

	/// <summary>Guest: the entry instruction named a run this side was not serving (the epoch is already adopted when this fires).</summary>
	public event Action<ulong>? EntryNamesAnotherRun;

	/// <summary>The host's own layer advance, its own message family (the send is paired with the start gate's expectation by the facade).</summary>
	private LayerDescentChannel? _descent;

	private LayerDescentChannel Descent => _descent ??= new LayerDescentChannel(_session, _sender, _generations, () => WorldParams = null, _log);

	/// <summary>Guest: the host's own layer advance for this side's generation arrived — start the local new-layer generation.</summary>
	public event Action<LayerDescentMsg>? LayerDescentReceived
	{
		add => Descent.Descended += value;
		remove => Descent.Descended -= value;
	}

	/// <summary>
	/// Guest: the enter-the-world instruction arrived. When it promises the run
	/// baseline behind it, the params this side still holds are a PREVIOUS run's —
	/// drop them, and the existing params wait at the generation boundary holds
	/// until the promised checkpoint set restores the host's baseline. The dropped
	/// instance is kept for the length of this event only: a receiver that REFUSES
	/// the instruction (it is already in the world the invite is about) cancels the
	/// drop, so an invite it does not follow cannot take the baseline its own
	/// generation is using.
	/// </summary>
	public void FireWorldJoinReceived(bool isTutorial, bool baselineFollows, bool freshRun)
	{
		_joinDroppedParams = null;
		var promisesBaseline = baselineFollows && _session.Role == SessionRole.Guest;
		if (promisesBaseline)
		{
			_joinDroppedParams = WorldParams;
			WorldParams = null;
		}

		WorldJoinReceived?.Invoke(isTutorial, freshRun);
		if (promisesBaseline && WorldParams is null)
		{
			// A followed entry needs a fresh projection even if its revision matches the previous entry.
			_kernelProtocol.ExpectWorldEntryCheckpoint();
		}

		_joinDroppedParams = null; // one instruction, one chance to cancel — no stale baseline outlives the event
	}

	/// <summary>Guest: the entry instruction named another run than the one this side was serving.</summary>
	public void FireEntryNamesAnotherRun(ulong runEpoch) => EntryNamesAnotherRun?.Invoke(runEpoch);

	/// <summary>Guest: the world join was REFUSED by the run-follow (already in or entering a world) — put back the baseline its drop took, so the generation in flight keeps its params.</summary>
	public void CancelWorldJoinBaselineDrop()
	{
		if (_joinDroppedParams is not { } parameters)
		{
			return;
		}

		WorldParams = parameters;
		_joinDroppedParams = null;
		_log.LogDebug("World join not followed — the baseline its promise dropped was restored.");
	}

	/// <summary>The baseline the current (synchronous) world-join event dropped — only while the event is running.</summary>
	private WorldStartParams? _joinDroppedParams;

	public event Action? WorldSnapshotCompleteReceived;

	public void FireWorldSnapshotCompleteReceived() => WorldSnapshotCompleteReceived?.Invoke();

	public void SendWorldSnapshotComplete(ulong targetSteamId)
	{
		if (_session.Role != SessionRole.Host || targetSteamId == 0)
		{
			return;
		}

		_sender.Send(targetSteamId, NetMsg.WorldSnapshotComplete, new WorldSnapshotCompleteMsg());
	}

	public event Action<RunFactsMsg, bool>? RunFactsReceived;

	/// <summary>Guest: the host's clocks arrived. <paramref name="layerTimerApplies"/> is false when the message's generation is not this side's — the clock is still applied (it is run-scoped), the layer timer is not.</summary>
	public void FireRunFactsReceived(RunFactsMsg facts, bool layerTimerApplies) => RunFactsReceived?.Invoke(facts, layerTimerApplies);

	/// <summary>
	/// Host only: send the run/layer clocks this host read off its live world, stamped
	/// with the kernel run baseline's generation — the same identity every layer-relative
	/// world report carries, so the receiver can refuse a value captured in another layer.
	/// Nothing is sent when no run baseline or no captured value exists: the receiver keeps
	/// its own values and names the absence, which is the pre-message behaviour rather than
	/// a guessed clock.
	///
	/// The clock is re-READ at this send point, not taken from the last published capture:
	/// a member enters its own world and starts counting there, so the value it needs is
	/// the host's total AT ITS ENTRY, while the last capture may be a whole layer old
	/// (batch 20261001-o row 1 measured 30.0 s and 85.6 s of shortfall, and the repair
	/// group re-sending that same value never converged). The live read is the adapter's
	/// (<see cref="INativeWorldFacts"/>, the only layer that can read the game's clock); a
	/// read that FAILS sends nothing at all, because the receiver maps the value onto its
	/// own world epoch — a stale absolute value would be mapped as if it were current.
	/// </summary>
	public void SendRunFacts(ulong targetSteamId)
	{
		if (_session.Role != SessionRole.Host || targetSteamId == 0)
		{
			return;
		}

		if (_nativeWorldFacts is { } live)
		{
			var fresh = live.CaptureRunClockFacts();
			if (fresh.Failure is not null)
			{
				_log.LogDebug(
					"[RunFacts] the live run clock could not be read for {Peer} ({Failure}) — nothing sent; the next send reads it again.",
					targetSteamId, fresh.Failure);
				return;
			}

			RunFacts = fresh;
		}

		var facts = RunFacts;
		if (facts is not { } captured || captured.Failure is not null)
		{
			_log.LogDebug("[RunFacts] nothing to send to {Peer} — this host has no captured run clock; it keeps its own clock and layer timer.", targetSteamId);
			return;
		}

		if (_generations.Current is not { } generation)
		{
			// No committed run baseline means no identity to stamp the values with, and an
			// unstamped absolute clock is exactly the value that could be written onto the
			// wrong layer.
			_log.LogDebug("[RunFacts] no committed run baseline — the run clock is not sent to {Peer}.", targetSteamId);
			return;
		}

		_sender.Send(targetSteamId, NetMsg.RunFacts, new RunFactsMsg
		{
			RunEpoch = generation.RunEpoch,
			LayerIndex = generation.LayerIndex,
			RunClockBase = captured.RunClockBase,
			LayerTimeSpent = captured.LayerTimeSpent,
			MaxTimePerLayer = captured.MaxTimePerLayer,
		});
	}

	public event Action<IReadOnlyList<DamagedBlock>>? BlockStateReceived
	{
		add => Blocks.BlockStateReceived += value;
		remove => Blocks.BlockStateReceived -= value;
	}

	public event Action<float, float>? EarthquakeStartReceived;

	public event Action<IReadOnlyList<KeypadEntryMsg>>? KeypadCodeReceived;

	public void FireKeypadCodeReceived(IReadOnlyList<KeypadEntryMsg> codes) => KeypadCodeReceived?.Invoke(codes);

	public event Action<IReadOnlyList<GeyserStateEntryMsg>>? GeyserStateReceived;

	public void FireGeyserStateReceived(IReadOnlyList<GeyserStateEntryMsg> geysers) => GeyserStateReceived?.Invoke(geysers);

	public void SendGeyserStateSnapshot(IReadOnlyList<GeyserStateEntryMsg> geysers, ulong? targetSteamId)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || geysers.Count == 0)
		{
			return;
		}

		var msg = new GeyserStateSnapshotMsg { Geysers = [.. geysers] };
		foreach (var member in _session.Members)
		{
			if (member.Handshaken && (targetSteamId is null || member.SteamId == targetSteamId.Value))
			{
				_sender.Send(member.SteamId, NetMsg.GeyserStateSnapshot, msg);
			}
		}
	}

	public void SendKeypadCodes(IReadOnlyList<KeypadEntryMsg> codes)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || codes.Count == 0)
		{
			return;
		}

		var msg = new KeypadCodeMsg { Codes = [.. codes] };
		foreach (var member in _session.Members)
		{
			if (member.Handshaken)
			{
				_sender.Send(member.SteamId, NetMsg.KeypadCode, msg);
			}
		}
	}

	public void FireBlockStateReceived(IReadOnlyList<DamagedBlock> blocks) => Blocks.FireBlockStateReceived(blocks);

	public event Action<BuildingEntityDamagedMsg>? BuildingEntityDamagedReceived;

	public void FireBuildingEntityDamagedReceived(BuildingEntityDamagedMsg message) =>
		BuildingEntityDamagedReceived?.Invoke(message);

	public event Func<EntityPosition, bool>? BuildingEntityOpenedReceived;
	public event Func<EntityPosition, IReadOnlyList<TrapDropEntryMsg>, bool>? BuildingOpenRequested;

	public bool FireBuildingEntityOpenedReceived(ulong opener, BuildingEntityOpenedMsg message)
	{
		if (!_session.SessionActive || message.Target is null
			|| WorldReportGeneration.Relate(_generations.Current, message.Generation) != WorldGenerationRelation.Current)
		{
			return false;
		}

		var target = KernelDomainWireMapper.FromWireEntityPosition(message.Target);
		if (_session.Role != SessionRole.Host)
		{
			return target.IsBuildingAddress() && BuildingEntityOpenedReceived?.Invoke(target) == true;
		}
		if (!_eventChannel.Opened.TryOpen(opener, target, message.Drops, BuildingOpenRequested))
		{
			return false;
		}
		BuildingEntityOpenedReceived?.Invoke(target);
		return true;
	}

	public bool SendBuildingEntityOpened(EntityPosition target, IReadOnlyList<TrapDropEntryMsg> drops)
	{
		if (!_session.SessionActive || !target.IsBuildingAddress() || _generations.Stamp() is not { } generation)
		{
			return false;
		}

		var msg = new BuildingEntityOpenedMsg { Target = KernelDomainWireMapper.ToWireEntityPosition(target), Generation = generation };
		if (_session.Role == SessionRole.Guest)
		{
			msg.Drops.AddRange(drops);
			return _sender.TrySend(_session.HostSteamId, NetMsg.BuildingEntityOpened, msg);
		}
		if (!_eventChannel.Opened.TryOpen(_session.LocalSteamId, target, drops, null))
		{
			return false;
		}
		_session.Broadcast(NetMsg.BuildingEntityOpened, msg);
		return true;
	}

	public void SendBuildingEntityDamaged(NetVector2 pos, float damage, bool playHitSound = true, bool playHitFlash = false, EntityPosition? target = null, float? health = null, SawContact contact = SawContact.None, NetworkEntityId? enemyId = null)
	{
		if (!_session.SessionActive || _generations.Stamp() is not { } generation)
		{
			return;
		}

		var msg = new BuildingEntityDamagedMsg
		{
			Position = pos.ToNetVector2Msg(),
			Damage = damage,
			PlayHitSound = playHitSound,
			PlayHitFlash = playHitFlash,
			Contact = contact,
			Target = target is { } identity ? KernelDomainWireMapper.ToWireEntityPosition(identity) : null,
			EnemyId = enemyId?.ToNetworkEntityIdMsg(),
			Generation = generation,
			Health = (target is not null || enemyId is not null) && _session.Role == SessionRole.Host ? health : null,
		};
		if (_session.Role == SessionRole.Host)
		{
			_session.Broadcast(NetMsg.BuildingEntityDamaged, msg);
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.BuildingEntityDamaged, msg);
		}
	}

	public void BroadcastEarthquakeStart(float duration, float nextDelay)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_session.Broadcast(NetMsg.EarthquakeStart, new EarthquakeStartMsg { Duration = duration, NextDelay = nextDelay });
	}

	public void FireEarthquakeStartReceived(float duration, float nextDelay)
	{
		_log.LogInformation("Earthquake started ({Duration:F1}s, next in {NextDelay:F0}s) — showing the effect, re-aligning the quake timer.", duration, nextDelay);
		EarthquakeStartReceived?.Invoke(duration, nextDelay);
	}

	public event Action<RadiationLineStateMsg>? RadiationLineStateReceived;

	public void FireRadiationLineStateReceived(RadiationLineStateMsg state) =>
		RadiationLineStateReceived?.Invoke(state);

	public void SetRadiationLineState(RadiationLineStateMsg state) => RadiationLineState = state;

	public void BroadcastRadiationLineState(RadiationLineStateMsg state)
	{
		RadiationLineState = state;
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_session.Broadcast(NetMsg.RadiationLineState, state);
		_log.LogDebug("Broadcast radiation-line state active={Active}, timeGone={TimeGone:F2}.", state.Active, state.TimeGone);
	}

	public void SendRadiationLineState(ulong targetSteamId)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive || RadiationLineState is null)
		{
			return;
		}

		_sender.Send(targetSteamId, NetMsg.RadiationLineState, RadiationLineState);
		_log.LogDebug("Sent radiation-line state (active={Active}, timeGone={TimeGone:F2}) to {Peer}.",
			RadiationLineState.Active, RadiationLineState.TimeGone, targetSteamId);
	}

	public void ReportBlockState(int x, int y, ushort block) => Blocks.ReportBlockState(x, y, block);

	public void RemoveBlockState(int x, int y) => Blocks.RemoveBlockState(x, y);

	public void SendBlockStateSnapshot(ulong targetSteamId) => Blocks.SendBlockStateSnapshot(targetSteamId);

	/// <summary>The drift backstop: the channel sends each in-world member only the rows that changed.</summary>
	public void ReconcileBlockTable(long nowMs) => Blocks.ReconcileBlockTable(nowMs);

	/// <summary>
	/// Announce the run before sending its checkpoint. A waiting guest adopts this epoch
	/// and holds generation until the promised baseline arrives. If the invitation could
	/// not be queued, the next retry must start with the invitation again.
	/// </summary>
	public void SendWorldJoin(bool isTutorial, ulong runEpoch, bool retry)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		// Only promise a baseline after the kernel has started or restored a run.
		var baselineFollows = _generations.Current is not null;
		if (baselineFollows)
		{
			playerStatus.EnsureEntryRoster();
		}

		// Send the new run identity before its checkpoint so the member can validate it.
		var msg = new WorldJoinMsg
		{
			IsTutorial = isTutorial,
			RunEpoch = runEpoch,
			RunBaselineFollows = baselineFollows,
			FreshRun = _freshRunCharacterChoice,
		};
		var invited = 0;
		foreach (var member in _session.Members)
		{
			if (!member.AwaitingWorldEntry || !_sender.TrySend(member.SteamId, NetMsg.WorldJoin, msg))
			{
				continue;
			}

			if (baselineFollows)
			{
				_kernelProtocol.SendCheckpoint(member.SteamId, entryRetry: retry);
			}

			invited++;
		}

		if (invited > 0)
		{
			_log.LogInformation("World join sent to {Members} member(s) (tutorial: {Tutorial}, run {Epoch}, baseline follows: {Baseline}, fresh run: {FreshRun}).",
				invited, isTutorial, runEpoch, baselineFollows, _freshRunCharacterChoice);
		}
	}

	public void SendWorldJoinTo(ulong steamId, ulong runEpoch)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		if (!_session.TryGetMember(steamId, out var member) || !member.Handshaken || member.InWorld)
		{
			_log.LogDebug("[Respawn] targeted world join to {Peer} skipped (not a handshaken menu-side member).", steamId);
			return;
		}

		var baselineFollows = _generations.Current is not null;
		if (baselineFollows)
		{
			playerStatus.EnsureEntryRoster(steamId);
		}
		var tutorial = WorldParams?.IsTutorial ?? false;
		if (!_sender.TrySend(steamId, NetMsg.WorldJoin, new WorldJoinMsg
		{
			IsTutorial = tutorial,
			RunEpoch = runEpoch,
			RunBaselineFollows = baselineFollows,
			FreshRun = _freshRunCharacterChoice,
		}))
		{
			return;
		}
		if (baselineFollows)
		{
			_kernelProtocol.SendCheckpoint(steamId);
		}

		_log.LogInformation("[Respawn] sent targeted world join to {Peer} (tutorial: {Tutorial}, run {Epoch}, baseline follows: {Baseline}).", steamId, tutorial, runEpoch, baselineFollows);
	}

	public IReadOnlyList<ulong> SendLayerDescent(bool twice, ulong podRequester, ulong podAttempt, int? targetLayer) => Descent.Send(twice, podRequester, podAttempt, targetLayer);

	public void FireLayerDescentReceived(LayerDescentMsg msg) => Descent.Receive(msg);

	/// <summary>
	/// Host: the world has ended — tell every member still standing in it to leave. Sent once, after the
	/// host's own leave completed; a member answers it through its own exit path.
	/// </summary>
	public void PublishRunEnded(long runId) =>
		_sender.SendToAll(_session.InWorldRemoteSteamIds(), NetMsg.RunEnded, new RunEndedMsg { RunId = runId });

	/// <summary>Guest: the host's world ended — raise it so the member's own leave path runs.</summary>
	public void FireRunEndedReceived(RunEndedMsg msg) => RunEndedReceived?.Invoke(msg);

	/// <summary>Guest: the host's world ended.</summary>
	public event Action<RunEndedMsg>? RunEndedReceived;

	public void PublishWorldParams(WorldStartParams parameters)
	{
		WorldParams = parameters;
		_log.LogInformation("Stored host world params ({StateBytes} bytes); kernel batches carry them to guests.",
			parameters.RandomState.Length);
	}

	public void ResetSessionState()
	{
		_descent?.Reset();
		WorldParams = null;
		_freshRunCharacterChoice = false;
		// The captured run clocks belong to the world that read them: a session that
		// ended must never hand the next run's members a dead run's clock.
		RunFacts = null;
		RadiationLineState = null;
		Blocks.Clear();
		_eventChannel.ResetConsumptions();
		_eventChannel.ResetOpenedEntities();
		_eventChannel.ResetBuildingEntityHealth();
		_eventChannel.ResetTrapLayouts();
	}

	internal void SetFreshRunCharacterChoice(bool freshRun) => _freshRunCharacterChoice = freshRun;

	// ---- World-fact capture and restore (the save system's world diff) ----
	// The save side reads these tables as the WIRE shapes a late joiner receives
	// (WorldFactLifecycle); the tables stay owned here, so the accessors below are
	// the only surface the save layer gets — no read-only view of the live
	// dictionary escapes this type.

	/// <summary>This peer's session role — the save layer's authority predicate reads it (a guest never writes a world archive).</summary>
	internal SessionRole Role => _session.Role;

	/// <summary>The host's block difference table in the wire shape the late-joiner snapshot already sends.</summary>
	internal IReadOnlyList<BlockStateEntryMsg> CaptureBlockStates() => Blocks.CaptureBlockStates();

	/// <summary>
	/// Host: upsert one restored block state. The cell is the identity, so a
	/// repeated cell simply wins (a snapshot never carries the same cell twice).
	/// Returns false when the table's cap refused a cell it does not already
	/// hold — the restore report counts it instead of reporting a clean restore.
	/// </summary>
	internal bool ApplyBlockState(BlockStateEntryMsg entry) => Blocks.ApplyBlockState(entry);

	/// <summary>
	/// A new world/layer is generating: every per-layer RUNTIME world-fact table
	/// starts empty — the block diff, and the kernel-backed world-entity tables the
	/// layer boundary always cleared. The partial block damage is not among them:
	/// it has no Runtime table, and the game regenerates its own list with the
	/// layer. The radiation line is deliberately kept: it is run state the boundary
	/// never touched.
	/// </summary>
	internal void ResetPerLayer() => ClearWorldFacts(includeRadiationLine: false, includeKernelWorldEntities: true);

	/// <summary>
	/// The save layer's restore reset: the snapshot is about to put back the whole
	/// Runtime world-fact set, so the block diff AND the radiation line start empty.
	///
	/// It deliberately does NOT clear the kernel-backed world-entity tables
	/// (consumptions, opened entities, building health): those are written THROUGH
	/// to the kernel by their registries, and the restore path runs
	/// <c>_kernel.Restore</c> — clearing them here would erase the facts that
	/// restore just applied. They are not part of the save layer's fact set; the
	/// kernel checkpoint owns them.
	/// </summary>
	internal void ResetForRestore() => ClearWorldFacts(includeRadiationLine: true, includeKernelWorldEntities: false);

	private void ClearWorldFacts(bool includeRadiationLine, bool includeKernelWorldEntities)
	{
		Blocks.Clear();
		if (includeRadiationLine)
		{
			RadiationLineState = null;
		}

		if (includeKernelWorldEntities)
		{
			_eventChannel.ResetConsumptions();
			_eventChannel.ResetOpenedEntities();
			_eventChannel.ResetBuildingEntityHealth();
			_eventChannel.ResetTrapLayouts();
		}
	}
}
