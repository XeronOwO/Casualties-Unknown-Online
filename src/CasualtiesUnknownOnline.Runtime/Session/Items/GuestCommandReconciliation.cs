using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Match local predictions to host verdicts. Only discrete, replayable actions retain a frame.</summary>
public sealed class GuestCommandReconciliation : ICuoService, IDisposable, IKernelPendingCommands, ISessionReset
{
	/// <summary>The re-report cadence: the first repeat goes out one interval after the report's own edge.</summary>
	internal const long IntervalMs = 5_000;

	/// <summary>Repeats per report (12 x 5 s ≈ 60 s), the same order as the host's own absolute resend cycle.</summary>
	internal const int MaxReports = 12;

	/// <summary>Outstanding reports kept per item — beyond it the oldest non-creation report is dropped.</summary>
	internal const int MaxPendingPerItem = 8;

	private readonly ISessionControl _session;
	private readonly PacketSender _sender;
	private readonly ItemKernelAuthority _authority;
	private readonly ITimeSource _time;
	private readonly ILogger<GuestCommandReconciliation> _log;

	/// <summary>The unacknowledged reports, keyed by item instance id, each item's queue in SEND ORDER (the item's creation first — it is the report no later one can replace).</summary>
	private readonly Dictionary<ulong, List<PendingCommand>> _pending = [];

	/// <summary>One pump's view of the queue. A send can deliver a verdict INSIDE the send call (a transport that dispatches inline, as the simulation harness does), and that answer closes a report while the pump is walking the table — so the pump walks a snapshot, never the live collections.</summary>
	private readonly List<PendingCommand> _scan = [];

	private readonly Dictionary<ulong, PendingCommand> _byOperation = [];

	public GuestCommandReconciliation(
		ISessionControl session,
		PacketSender sender,
		ItemKernelAuthority authority,
		ITimeSource time,
		ILogger<GuestCommandReconciliation> log)
	{
		_session = session;
		_sender = sender;
		_authority = authority;
		_time = time;
		_log = log;
		_session.SessionEnded += ResetSessionState;
		_authority.CheckpointRestored += OnCheckpointRestored;
		_authority.BatchApplied += OnBatchApplied;
	}

	/// <summary>The reports still awaiting the host's verdict, across every item (the window's live size).</summary>
	internal int PendingCount => _byOperation.Count;

	// A prior use can commit after the guest has already reported removal.
	// Do not mask a correction for a different definition or a refused destroy.
	internal bool DestroyOvertookCorrection(ulong itemId, string definitionId) =>
		_pending.TryGetValue(itemId, out var queue)
		&& queue.Exists(static report => !report.Superseded && report.Kind == WireCommandKind.ItemDestroy)
		&& _authority.FindItem(itemId) is { } row && row.Identity.DefinitionId == definitionId;

	/// <summary>The unconfirmed pickup that placed this item in the guest's hand.</summary>
	internal ulong? PendingPickupOperation(ulong itemId) =>
		_pending.TryGetValue(itemId, out var queue)
			? queue.FindLast(report => !report.Superseded && report.Kind is WireCommandKind.ItemPickup or WireCommandKind.ItemContainerTakeOut)?.OperationId
			: null;

	/// <summary>One item's outstanding reports, oldest first (the test surface for the queue's ordering).</summary>
	internal IReadOnlyList<WireCommandKind> PendingKindsFor(ulong itemId) =>
		_pending.TryGetValue(itemId, out var queue)
			? [.. queue.ConvertAll(pending => pending.Kind)]
			: [];

	/// <summary>How many re-reports each of one item's outstanding reports has already sent, oldest first (the test surface for a restore keeping the window's cadence and budget).</summary>
	internal IReadOnlyList<int> PendingReportsFor(ulong itemId) =>
		_pending.TryGetValue(itemId, out var queue)
			? [.. queue.ConvertAll(pending => pending.Reports)]
			: [];

	void ICuoService.Initialize()
	{
	}

	void ICuoService.Start()
	{
	}

	void ICuoService.Stop()
	{
	}

	void ICuoService.Update() => Pump(_time.NowMs);

	void IDisposable.Dispose()
	{
		_session.SessionEnded -= ResetSessionState;
		_authority.CheckpointRestored -= OnCheckpointRestored;
		_authority.BatchApplied -= OnBatchApplied;
	}

	/// <summary>The Application layer's pending-command port: the replication surface tracks and closes re-reportable commands through it. Each forwarder goes to the internal method that owns the behaviour, which keeps the doc comments on their implementations.</summary>
	void IKernelPendingCommands.Track(WireCommand command, ulong operationId, ProtocolFrame frame, WirePayloadType payloadType, ulong runEpoch) =>
		Track(command, operationId, frame, payloadType, runEpoch);

	void IKernelPendingCommands.ClearCommitted(ulong operationId) => ClearCommitted(operationId);

	bool IKernelPendingCommands.ClearRejected(WireCommandKind kind, ulong itemId, ulong operationId) => ClearRejected(kind, itemId, operationId);

	internal void Track(WireCommand command, ulong operationId, ProtocolFrame frame, WirePayloadType payloadType, ulong runEpoch)
	{
		var retry = IsReReported(payloadType);
		var itemId = command.Identity.InstanceId;
		if (itemId == 0 || (!retry && command.Kind is not (WireCommandKind.ItemUse or WireCommandKind.ItemUpdateState
			or WireCommandKind.ItemContainerSync or WireCommandKind.ActivateMercenaryRun)))
		{
			return;
		}

		if (!_pending.TryGetValue(itemId, out var queue))
		{
			queue = [];
			_pending[itemId] = queue;
		}

		// A later judgment can close first. Earlier input must never regain rollback ownership.
		for (var i = queue.Count - 1; i >= 0; i--)
		{
			var previous = queue[i];
			if (!Supersedes(command.Kind, previous.Kind))
			{
				continue;
			}
			previous.Superseded = true;
			if (previous.Frame is null || previous.Kind == WireCommandKind.ItemDataWrite)
			{
				_byOperation.Remove(previous.OperationId);
				queue.RemoveAt(i);
			}
		}
		if (queue.Count >= MaxPendingPerItem)
		{
			var dropped = DropOldestNonCreation(queue);
			_byOperation.Remove(dropped.OperationId);
		}
		var pending = new PendingCommand(itemId, operationId, command.Kind, retry ? frame : null, runEpoch, command.LayerIndex, _time.NowMs);
		queue.Add(pending);
		_byOperation.Add(operationId, pending);
	}

	private static bool Supersedes(WireCommandKind next, WireCommandKind previous) => next switch
	{
		WireCommandKind.ItemSpawn => false,
		WireCommandKind.ItemUse or WireCommandKind.ItemUpdateState or WireCommandKind.ItemDataWrite =>
			previous is WireCommandKind.ItemUse or WireCommandKind.ItemUpdateState or WireCommandKind.ItemDataWrite,
		WireCommandKind.ItemContainerSync or WireCommandKind.ActivateMercenaryRun => previous == next,
		_ => !IsCreation(previous) && previous != WireCommandKind.ActivateMercenaryRun,
	};

	internal void ClearCommitted(ulong operationId)
	{
		if (_byOperation.TryGetValue(operationId, out var pending))
		{
			Remove(pending);
		}
	}

	internal bool ClearRejected(WireCommandKind kind, ulong itemId, ulong operationId)
	{
		if (!_byOperation.TryGetValue(operationId, out var pending) || pending.ItemId != itemId || pending.Kind != kind)
		{
			return false;
		}
		Remove(pending);
		return !pending.Superseded;
	}

	private void Remove(PendingCommand pending)
	{
		_byOperation.Remove(pending.OperationId);
		var queue = _pending[pending.ItemId];
		queue.Remove(pending);
		if (queue.Count == 0)
		{
			_pending.Remove(pending.ItemId);
		}
	}

	private void Pump(long nowMs)
	{
		if (_session.Role != SessionRole.Guest || !_session.SessionActive)
		{
			ResetSessionState();
			return;
		}
		if (_pending.Count == 0)
		{
			return;
		}

		foreach (var queue in _pending.Values)
		{
			foreach (var pending in queue)
			{
				if (nowMs < pending.WindowMs)
				{
					pending.WindowMs = nowMs;
				}
				if (nowMs - pending.WindowMs >= (pending.Frame is null ? MaxReports * IntervalMs : IntervalMs))
				{
					_scan.Add(pending);
				}
			}
		}
		foreach (var pending in _scan)
		{
			if (!_byOperation.ContainsKey(pending.OperationId))
			{
				continue;
			}
			if (pending.Frame is null)
			{
				Remove(pending);
				continue;
			}
			if (pending.Reports >= MaxReports)
			{
				Remove(pending);
				_log.LogWarning("[ItemCommand] {Kind} on item {ItemId} (operation {Operation}) was not answered by the host after {Reports} re-report(s): awaiting the next item report or world entry.",
					pending.Kind, pending.ItemId, pending.OperationId, pending.Reports);
				continue;
			}
			pending.WindowMs = nowMs;
			if (!_sender.TrySend(_session.HostSteamId, NetMsg.KernelEnvelope, pending.Frame))
			{
				continue;
			}
			pending.Reports++;
		}
		_scan.Clear();
	}

	public void ResetSessionState()
	{
		_pending.Clear();
		_byOperation.Clear();
	}

	private void OnCheckpointRestored(GameCheckpoint checkpoint)
	{
		var before = PendingCount;
		Prune(checkpoint.RunEpoch.Value, checkpoint.Run?.LayerIndex ?? 0);
		if (before > PendingCount)
		{
			_log.LogWarning("[ItemCommand] Dropped {Count} report(s) stamped for another run or layer.", before - PendingCount);
		}
		if (PendingCount > 0)
		{
			_log.LogInformation("[ItemCommand] Kept {Count} report(s) across the world baseline restored at revision {Revision}.", PendingCount, checkpoint.GlobalRevision);
		}
	}

	private void OnBatchApplied(CommittedBatch batch)
	{
		if (_pending.Count == 0)
		{
			return;
		}
		foreach (var change in batch.Events)
		{
			if (change is RunAdvancedEvent advanced)
			{
				Prune(batch.RunEpoch.Value, advanced.Run.LayerIndex);
			}
		}
	}

	private void Prune(ulong runEpoch, int layerIndex)
	{
		if (_pending.Count == 0)
		{
			return;
		}
		foreach (var pending in new List<PendingCommand>(_byOperation.Values))
		{
			if (pending.RunEpoch != runEpoch || (WireCommandAuthorityPolicy.IsLayerBound(pending.Kind) && pending.LayerIndex != layerIndex))
			{
				Remove(pending);
			}
		}
	}

	private static PendingCommand DropOldestNonCreation(List<PendingCommand> queue)
	{
		var index = queue.FindIndex(pending => pending.Frame is null);
		if (index < 0)
		{
			index = Math.Max(0, queue.FindIndex(pending => !IsCreation(pending.Kind)));
		}

		var dropped = queue[index];
		queue.RemoveAt(index);
		return dropped;
	}

	private static bool IsReReported(WirePayloadType payloadType) => payloadType switch
	{
		WirePayloadType.ItemSpawnCommand => true,
		WirePayloadType.ItemPickupCommand => true,
		WirePayloadType.ItemContainerTakeOutCommand => true,
		WirePayloadType.ItemDropCommand => true,
		WirePayloadType.ItemDestroyCommand => true,
		WirePayloadType.ItemApplyLimbCommand => true,
		WirePayloadType.ItemRemoveLimbCommand => true,
		WirePayloadType.ItemDataWriteCommand => true,
		_ => false,
	};

	/// <summary>The item's creation report — the one report no later report about the item can stand in for.</summary>
	private static bool IsCreation(WireCommandKind kind) => kind == WireCommandKind.ItemSpawn;

	/// <summary>One unacknowledged report: the exact frame that was sent (so the repeat is the same operation), the run it was stamped for, its cadence state and its spent budget.</summary>
	private sealed class PendingCommand(ulong itemId, ulong operationId, WireCommandKind kind, ProtocolFrame? frame, ulong runEpoch, int layerIndex, long windowMs)
	{
		internal ulong ItemId { get; } = itemId;

		internal ulong OperationId { get; } = operationId;

		internal WireCommandKind Kind { get; } = kind;

		internal ProtocolFrame? Frame { get; } = frame;
		internal bool Superseded { get; set; }
		internal int LayerIndex { get; } = layerIndex;

		/// <summary>The run epoch the frame carries — a report that outlives its run cannot be judged and is dropped when a baseline settles the identity.</summary>
		internal ulong RunEpoch { get; } = runEpoch;

		/// <summary>When the current cadence window started (or the last re-report went out).</summary>
		internal long WindowMs { get; set; } = windowMs;

		/// <summary>Re-reports that actually left this client.</summary>
		internal int Reports { get; set; }
	}
}
