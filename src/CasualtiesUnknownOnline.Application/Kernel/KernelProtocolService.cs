using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Protocol.Versioning;
using CasualtiesUnknownOnline.Protocol.Wire;
using Microsoft.Extensions.Logging;
using System.Threading;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>
/// Kernel protocol service. It rides the existing transport as a
/// kernel-envelope frame whose payload is a
/// <see cref="ProtocolFrame"/>. On the host it executes decoded commands and
/// broadcasts committed batches; on the guest it restores checkpoints and
/// applies committed batches to the replay kernel.
/// </summary>
public sealed class KernelProtocolService : IKernelProtocolControl, IDisposable
{
	private const int JournalCapacity = 2048;

	private readonly IKernelSessionFacts _session;
	private readonly IKernelFrameSender _sender;
	private readonly IKernelCheckpointSource _checkpointSource;
	private readonly IKernelCommandExecution _execution;
	private readonly IKernelBatchApplication _batches;
	private readonly RefusedItemCreations _refusedCreations;
	private readonly IKernelPendingCommands _pendingCommands;
	private readonly ILogger<KernelProtocolService> _log;
	private readonly KernelProtocolCommandHandler _commandHandler;
	private readonly List<CommittedBatch> _journal = [];
	private readonly GuestBatchReceiver _batchReceiver;
	private readonly KernelStateStreamService _stateStreams;
	private readonly GuestCheckpointReceiver _checkpointReceiver;
	private readonly HashSet<ulong> _staleStreamEpochWarned = [];
	private long _nextMessageId;
	private long _nextOperation = (uint)Guid.NewGuid().GetHashCode();

	/// <summary>
	/// The run epoch of the last committed batch this host sent. A change means the
	/// guest is still holding the previous run; the re-baseline checkpoint must reach
	/// every peer before the new run's first batch, or the guest drops that batch as
	/// foreign-epoch (measured 2026-11-22: five batches dropped 14 ms before the
	/// announcement).
	/// </summary>
	private ulong _announcedRunEpoch;

	/// <summary>
	/// How many times each peer has asked for a journal range that starts at the same revision.
	///
	/// A range request is the guest's repair path, and the host honours it by re-sending the range. The
	/// repair can only work while the first revision of it is applicable; when it is not, the guest asks
	/// again on every later batch, the end of the range grows and the same history is re-sent forever
	/// (measured 2026-11-22, `.acceptance/bisect-b`: `Sent 105 journal batch(es) 730..834` inside one
	/// second, both clients unresponsive, the host log 813 MB in five minutes). A second request with the
	/// same start is that proof: the pair needs a new baseline, and the checkpoint is the protocol's own
	/// way to give it one.
	/// </summary>
	private readonly Dictionary<(ulong Sender, ulong Start), int> _rangeRepeats = [];

	public event Action<IReadOnlyList<WireItemMoveEntry>>? ItemMovesReceived;

	public event Action<WirePayloadType, WireStateStream>? ItemStateStreamReceived;

	public event Action<ulong, WirePayloadType, WireStateStream>? EntityStateStreamReceived;

	/// <summary>
	/// The host judged one of this member's reports and refused it. The FIRST
	/// argument is the kind of the report the verdict answers
	/// (<c>WireCommand.RefusedKind</c>), because one member can have several reports
	/// in flight for the same item and they settle differently on this side: a
	/// refused pickup rolls back, a refused console write puts the item's recorded
	/// state back. Consumers must switch on it rather than assume.
	/// </summary>
	public event Action<WireCommandKind, ulong, RejectionReason>? CommandRejected;

	public KernelProtocolService(
		IKernelSessionFacts session,
		IKernelFrameSender sender,
		IKernelItemFacts items,
		IKernelCommandExecution execution,
		IKernelCheckpointSource checkpointSource,
		IKernelBatchApplication batches,
		RefusedItemCreations refusedCreations,
		IKernelPendingCommands pendingCommands,
		KernelCommandGateway gateway,
		IKernelItemDataNormalizer itemDataNormalizer,
		ICarriedRegistrationFacts carriedRegistrations,
		ILogger<KernelProtocolService> log)
	{
		_session = session;
		_sender = sender;
		_checkpointSource = checkpointSource;
		_execution = execution;
		_batches = batches;
		_refusedCreations = refusedCreations;
		_pendingCommands = pendingCommands;
		_log = log;
		_stateStreams = new KernelStateStreamService(session, sender, checkpointSource, payloadType => CreateHeader(payloadType, 0));
		_checkpointReceiver = new GuestCheckpointReceiver(checkpointSource, batches, log);
		_batchReceiver = new GuestBatchReceiver(session, checkpointSource, batches, pendingCommands, SendCommand, log);
		_commandHandler = new KernelProtocolCommandHandler(session, sender, items, execution, checkpointSource, refusedCreations, gateway, itemDataNormalizer, carriedRegistrations, log);
		_batches.BatchCommitted += BroadcastCommittedBatch;
		_batches.CheckpointRestored += _batchReceiver.OnCheckpointRestored;
		_session.SessionEnded += ResetSessionState;
	}

	public void Dispose()
	{
		_batches.BatchCommitted -= BroadcastCommittedBatch;
		_batches.CheckpointRestored -= _batchReceiver.OnCheckpointRestored;
		_session.SessionEnded -= ResetSessionState;
	}

	public void BroadcastCommittedBatch(CommittedBatch batch)
	{
		if (!_session.IsHost || !_session.SessionActive)
		{
			return;
		}

		var runChanged = _announcedRunEpoch != 0 && batch.RunEpoch.Value != _announcedRunEpoch;
		_announcedRunEpoch = batch.RunEpoch.Value;
		var dropped = PruneJournalToEpoch(batch.RunEpoch);
		_journal.Add(batch);
		if (_journal.Count > JournalCapacity)
		{
			_journal.RemoveRange(0, _journal.Count - JournalCapacity);
		}

		if (runChanged)
		{
			_rangeRepeats.Clear();
			// A new run's first batch is the edge where the journal lost the previous run
			// (PruneJournalToEpoch above). Announce the new run BEFORE the batch to the
			// peers that are already in the world: they can apply it now, while a peer
			// outside the world receives the new baseline on entry instead (and must not
			// have its old world replaced by a switch it has not been told about).
			// Measured 2026-11-22: five batches were dropped 14 ms before the announcement.
			// The checkpoint is idempotent for a peer that is already there.
			var peers = _session.InWorldPeerIds.ToArray();
			foreach (var peer in peers)
			{
				SendCheckpoint(peer, rebaseline: true);
			}

			_log.LogInformation("Re-baselined {Members} member(s) at run {Epoch} before its first batch (dropped {Dropped} journal batch(es) of another run).",
				peers.Length, batch.RunEpoch.Value, dropped);
		}

		var frame = new ProtocolFrame
		{
			Kind = EnvelopeKind.CommittedBatch,
			CommittedBatch = new CommittedBatchEnvelope
			{
				Header = CreateHeader(WirePayloadType.CommittedBatch, batch.OperationId.Value, batch),
				Batch = KernelWireMapper.ToWireBatch(batch),
			},
		};

		SendToGuests(frame);
	}

	public void SendCheckpoint(ulong targetSteamId, bool rebaseline = false, bool entryRetry = false)
	{
		if (!_session.IsHost || !_session.SessionActive)
		{
			return;
		}

		var checkpoint = _checkpointSource.CreateCheckpoint();
		PruneJournalToEpoch(checkpoint.RunEpoch);
		var chunks = WireCheckpointAssembler.Split(checkpoint);
		foreach (var chunk in chunks)
		{
			var frame = new ProtocolFrame
			{
				Kind = EnvelopeKind.Checkpoint,
				Checkpoint = new CheckpointEnvelope
				{
					Header = CreateHeader(WirePayloadType.CheckpointChunk, 0, baseRevision: checkpoint.GlobalRevision, runEpoch: checkpoint.RunEpoch.Value),
					Checkpoint = chunk,
					Rebaseline = rebaseline,
					EntryRetry = entryRetry,
				},
			};
			_sender.Send(targetSteamId, frame);
		}

		foreach (var batch in _journal)
		{
			if (batch.GlobalRevision <= checkpoint.GlobalRevision)
			{
				continue;
			}

			var frame = new ProtocolFrame
			{
				Kind = EnvelopeKind.CommittedBatch,
				CommittedBatch = new CommittedBatchEnvelope
				{
					Header = CreateHeader(WirePayloadType.CommittedBatch, batch.OperationId.Value, batch),
					Batch = KernelWireMapper.ToWireBatch(batch),
				},
			};
			_sender.Send(targetSteamId, frame);
		}

		_log.LogInformation("Sent kernel checkpoint at revision {Revision} to {Target} with {Journal} tail batch(es).",
			checkpoint.GlobalRevision, targetSteamId, _journal.Count(b => b.GlobalRevision > checkpoint.GlobalRevision));
	}

	public ulong CurrentRunEpoch => _checkpointSource.CurrentRunEpoch.Value;

	public void AdoptHostRunEpoch(ulong runEpoch) => _checkpointReceiver.AdoptHostRunEpoch(runEpoch);

	public void ExpectWorldEntryCheckpoint() => _checkpointReceiver.ExpectWorldEntryCheckpoint();

	public event Action<ulong>? RunAdoptedWithoutInstruction
	{
		add => _checkpointReceiver.RunAdoptedWithoutInstruction += value;
		remove => _checkpointReceiver.RunAdoptedWithoutInstruction -= value;
	}

	public void SendCommand(WireCommand command, WirePayloadType payloadType)
	{
		if (!_session.IsGuest || !_session.SessionActive || _session.HostSteamId == 0)
		{
			return;
		}

		if (WireCommandAuthorityPolicy.IsLayerBound(command.Kind))
		{
			command.LayerIndex = _checkpointSource.CurrentLayerIndex ?? 0;
		}
		var sequence = (ulong)Interlocked.Increment(ref _nextOperation);
		var header = CreateHeader(payloadType, EncodeOperationId(_session.LocalSteamId, sequence));
		var frame = new ProtocolFrame
		{
			Kind = EnvelopeKind.Command,
			Command = new CommandEnvelope
			{
				Header = header,
				Command = command,
			},
		};
		// The unacknowledged-report window (audit row I5) re-sends this exact frame
		// until the host's verdict arrives. Registered BEFORE the send: a transport that
		// dispatches inline (the simulation harness does) can deliver the verdict inside
		// the send call, and one that arrived before the registration would be lost,
		// leaving the window open on a report the host has already judged. Tracked even
		// when the transport refuses the send, because the window's first repeat is what
		// heals a send that never left.
		_pendingCommands.Track(command, header.OperationId, frame, payloadType, header.RunEpoch);
		_sender.TrySend(_session.HostSteamId, frame);
	}

	public void SendStateStreamTo(ulong targetSteamId, WireStateStream stream, WirePayloadType payloadType, bool reliable = false) =>
		_stateStreams.SendStateStreamTo(targetSteamId, stream, payloadType, reliable);

	public void BroadcastStateStream(WireStateStream stream, WirePayloadType payloadType, bool reliable = false) =>
		_stateStreams.BroadcastStateStream(stream, payloadType, reliable);

	public void BroadcastStateStreamTo(IEnumerable<ulong> targets, WireStateStream stream, WirePayloadType payloadType, bool reliable = false) =>
		_stateStreams.BroadcastStateStreamTo(targets, stream, payloadType, reliable);

	public void SendItemStateStreamTo(ulong targetSteamId, IReadOnlyList<WireWorldItemState> items, WirePayloadType payloadType, bool reliable = true) =>
		_stateStreams.SendItemStateStreamTo(targetSteamId, items, payloadType, reliable);

	public void BroadcastItemStateStream(IReadOnlyList<WireWorldItemState> items, WirePayloadType payloadType, bool reliable = false) =>
		_stateStreams.BroadcastItemStateStream(items, payloadType, reliable);

	public void BroadcastItemStateStreamTo(IEnumerable<ulong> targets, IReadOnlyList<WireWorldItemState> items, WirePayloadType payloadType, bool reliable = false) =>
		_stateStreams.BroadcastItemStateStreamTo(targets, items, payloadType, reliable);

	public void HandleFrame(ulong sender, ProtocolFrame frame)
	{
		if (frame is null)
		{
			_log.LogWarning("Dropped null kernel protocol frame from {Sender}.", sender);
			return;
		}

		if (!ProtocolFrameValidator.TryValidate(frame, sender, out var validationError))
		{
			_log.LogWarning("Dropped invalid kernel protocol frame from {Sender}: {Reason}.",
				sender, validationError);
			return;
		}

		if (_session.IsHost)
		{
			HandleHostFrame(sender, frame);
		}
		else if (_session.IsGuest && sender == _session.HostSteamId)
		{
			HandleGuestFrame(sender, frame);
		}
		else
		{
			_log.LogWarning("Dropped kernel protocol frame from {Sender} while role is {Role}.", sender, _session.RoleName);
		}
	}

	public void SendCommandRejected(ulong targetSteamId, ulong itemId, RejectionReason reason) => _commandHandler.SendCommandRejected(targetSteamId, itemId, reason);

	private int PruneJournalToEpoch(RunEpoch epoch)
	{
		var removed = _journal.RemoveAll(batch => batch.RunEpoch != epoch);
		if (removed > 0)
		{
			_log.LogInformation("Dropped {Count} kernel journal batch(es) from another run at epoch {Epoch}.",
				removed, epoch.Value);
		}

		return removed;
	}

	public void ResetSessionState()
	{
		_batches.ResetSessionState();
		_journal.Clear();
		_checkpointReceiver.ResetSessionState();
		_batchReceiver.Clear();
		_nextMessageId = 0;
		_rangeRepeats.Clear();
		_announcedRunEpoch = 0;
		_staleStreamEpochWarned.Clear();
		_stateStreams.Reset();
		_refusedCreations.Reset(); // item ids are session-partitioned: a finished session's creation tombstones must not refuse the next session's ids
	}

	private void HandleHostFrame(ulong sender, ProtocolFrame frame)
	{
		switch (frame.Kind)
		{
			case EnvelopeKind.Command when frame.Command is not null:
				HandleCommand(sender, frame.Command);
				break;
			case EnvelopeKind.CommittedBatch:
			case EnvelopeKind.Checkpoint:
				_log.LogWarning("Dropped unexpected {Kind} envelope from guest {Sender}.", frame.Kind, sender);
				break;
			case EnvelopeKind.StateStream when frame.StateStream is not null:
				HandleStateStream(sender, frame.StateStream);
				break;
			default:
				_log.LogWarning("Dropped unknown kernel envelope kind {Kind} from {Sender}.", frame.Kind, sender);
				break;
		}
	}

	private void HandleGuestFrame(ulong sender, ProtocolFrame frame)
	{
		switch (frame.Kind)
		{
			case EnvelopeKind.Checkpoint when frame.Checkpoint is not null:
				_checkpointReceiver.HandleChunk(sender, frame.Checkpoint);
				break;
			case EnvelopeKind.CommittedBatch when frame.CommittedBatch is not null:
				_batchReceiver.Receive(sender, frame.CommittedBatch);
				break;
			case EnvelopeKind.Command when frame.Command is not null && frame.Command.Header.PayloadType == WirePayloadType.CommandRejected:
				HandleCommandRejected(frame.Command);
				break;
			case EnvelopeKind.Command:
				_log.LogWarning("Dropped command envelope from host {Sender}.", sender);
				break;
			case EnvelopeKind.StateStream when frame.StateStream is not null:
				HandleStateStream(sender, frame.StateStream);
				break;
			default:
				_log.LogWarning("Dropped unknown kernel envelope kind {Kind} from {Sender}.", frame.Kind, sender);
				break;
		}
	}

	private void HandleCommandRejected(CommandEnvelope envelope)
	{
		var itemId = envelope.Command.Identity.InstanceId;
		var reason = (RejectionReason)envelope.Command.RejectionReason;
		var refusedKind = envelope.Command.RefusedKind;
		if (envelope.Header.RunEpoch != CurrentRunEpoch)
		{
			return;
		}
		// Block and trap drops originate outside the kernel command channel.
		if (envelope.Header.OperationId == 0 ? refusedKind != WireCommandKind.ItemSpawn
			: !_pendingCommands.ClearRejected(refusedKind, itemId, envelope.Header.OperationId))
		{
			return;
		}
		_log.LogWarning("Kernel command rejected by host for item {ItemId}: {RefusedKind} refused ({Reason}).",
			itemId, refusedKind, reason);
		CommandRejected?.Invoke(refusedKind, itemId, reason);
	}

	private void HandleStateStream(ulong sender, StateStreamEnvelope envelope)
	{
		// Old-run streams must not pollute the new run. The stream sequence spaces
		// reset per session, so a late frame from the previous run would otherwise
		// look fresh; the header epoch is the authoritative filter (glossary:
		// "all old-epoch commands, batches, and stream packets are rejected").
		var currentEpoch = _checkpointSource.CurrentRunEpoch.Value;
		if (envelope.Header.RunEpoch != currentEpoch)
		{
			// Warn once per sender: a 20 Hz stream from a mismatched epoch would
			// otherwise flood the log for the rest of the connection.
			if (_staleStreamEpochWarned.Add(sender))
			{
				_log.LogWarning("Dropped state stream with stale run epoch {Epoch} from {Sender} (current {Current}); further drops for this peer log at debug.",
					envelope.Header.RunEpoch, sender, currentEpoch);
			}
			else
			{
				_log.LogDebug("Dropped state stream with stale run epoch {Epoch} from {Sender} (current {Current}).",
					envelope.Header.RunEpoch, sender, currentEpoch);
			}

			return;
		}

		if (envelope.Stream.ItemMoves.Count > 0)
		{
			ItemMovesReceived?.Invoke(envelope.Stream.ItemMoves);
		}

		// An empty census is a complete snapshot. Other streams with no item rows leave the ground alone.
		if (envelope.Header.PayloadType is WirePayloadType.ItemSnapshotStream or WirePayloadType.WorldItemsSnapshotStream)
		{
			ItemStateStreamReceived?.Invoke(envelope.Header.PayloadType, envelope.Stream);
		}

		if (envelope.Stream.PlayerStates.Count > 0 || envelope.Stream.EnemyStates.Count > 0)
		{
			EntityStateStreamReceived?.Invoke(sender, envelope.Header.PayloadType, envelope.Stream);
		}
	}

	private void HandleCommand(ulong sender, CommandEnvelope envelope)
	{
		var currentEpoch = _checkpointSource.CurrentRunEpoch.Value;
		if (envelope.Header.RunEpoch != currentEpoch)
		{
			_log.LogWarning("Command from {Sender} has epoch {Epoch}; current is {Current} — dropped.",
				sender, envelope.Header.RunEpoch, currentEpoch);
			return;
		}

		if (envelope.Command.Kind == WireCommandKind.RangeRequest)
		{
			HandleRangeRequest(sender, envelope.Command);
			return;
		}

		if (WireCommandAuthorityPolicy.IsLayerBound(envelope.Command.Kind)
			&& envelope.Command.LayerIndex != (_checkpointSource.CurrentLayerIndex ?? 0))
		{
			return;
		}
		if (_execution.TryGetCommitted(new OperationId(envelope.Header.OperationId), out var original))
		{
			if (original.Actor.Value == sender)
			{
				SendBatchTo(sender, original);
			}
			return;
		}

		_commandHandler.Handle(sender, envelope);
	}

	private void HandleRangeRequest(ulong sender, WireCommand command)
	{
		var start = command.RangeStart;
		var end = command.RangeEnd;
		if (start > end || start == 0)
		{
			_log.LogWarning("Ignoring invalid range request from {Sender}: {Start}..{End}.", sender, start, end);
			return;
		}

		PruneJournalToEpoch(_checkpointSource.CurrentRunEpoch);

		// A peer that asks for the same start twice is not being repaired by re-sending that history: the
		// revision where it starts cannot be applied, and every later batch adds a new end and another
		// copy (measured 2026-11-22). Give it a baseline instead — the guest rebases on the checkpoint and
		// the journal continues from there.
		var key = (sender, start);
		_rangeRepeats.TryGetValue(key, out var repeats);
		repeats++;
		if (_rangeRepeats.Count > 64)
		{
			// A long session can accumulate starts; the map is a bound, not a ledger.
			_rangeRepeats.Clear();
		}

		_rangeRepeats[key] = repeats;
		if (repeats > 1)
		{
			_log.LogWarning(
				"Range from {Sender} starting at {Start} has been requested {Repeats} times; sending a checkpoint instead of the history.",
				sender, start, repeats);
			SendCheckpoint(sender);
			return;
		}

		if (_journal.Count == 0)
		{
			SendCheckpoint(sender);
			return;
		}

		var first = _journal[0].GlobalRevision;
		var last = _journal[_journal.Count - 1].GlobalRevision;
		if (start < first || end > last)
		{
			_log.LogInformation("Range request {Start}..{End} from {Sender} is outside journal {First}..{Last} — sending fresh checkpoint.",
				start, end, sender, first, last);
			SendCheckpoint(sender);
			return;
		}

		var batches = _journal.Where(b => b.GlobalRevision >= start && b.GlobalRevision <= end).ToList();
		if (batches.Count == 0)
		{
			SendCheckpoint(sender);
			return;
		}

		foreach (var batch in batches)
		{
			SendBatchTo(sender, batch);
		}

		_log.LogInformation("Sent {Count} journal batch(es) {Start}..{End} to {Sender}.",
			batches.Count, start, end, sender);
	}

	private void SendBatchTo(ulong targetSteamId, CommittedBatch batch)
	{
		var frame = new ProtocolFrame
		{
			Kind = EnvelopeKind.CommittedBatch,
			CommittedBatch = new CommittedBatchEnvelope
			{
				Header = CreateHeader(WirePayloadType.CommittedBatch, batch.OperationId.Value, batch),
				Batch = KernelWireMapper.ToWireBatch(batch),
			},
		};
		_sender.Send(targetSteamId, frame);
	}

	private void SendToGuests(ProtocolFrame frame, bool reliable = true)
	{
		foreach (var peerId in _session.HandshakenPeerIds)
		{
			_sender.Send(peerId, frame, reliable);
		}
	}

	private static ulong EncodeOperationId(ulong sender, ulong counter)
	{
		var senderLow = (uint)(sender ^ (sender >> 32));
		return ((ulong)senderLow << 32) | (counter & 0xFFFFFFFF);
	}

	private EnvelopeHeader CreateHeader(WirePayloadType payloadType, ulong operationId, CommittedBatch? batch = null, ulong? baseRevision = null, ulong? runEpoch = null) =>
		new()
		{
			ProtocolVersion = ProtocolConstants.EnvelopeVersion,
			RunEpoch = runEpoch ?? batch?.RunEpoch.Value ?? _checkpointSource.CurrentRunEpoch.Value,
			SenderId = _session.LocalSteamId,
			MessageId = (ulong)Interlocked.Increment(ref _nextMessageId),
			OperationId = operationId,
			BaseGlobalRevision = baseRevision ?? (batch is null ? 0 : batch.GlobalRevision - 1),
			PayloadType = payloadType,
		};
}
