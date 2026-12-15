using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.Protocol.Wire;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Application.Kernel;

/// <summary>Applies host batches in revision order and requests missing revisions.</summary>
internal sealed class GuestBatchReceiver(
	IKernelSessionFacts session,
	IKernelCheckpointSource checkpoints,
	IKernelBatchApplication batches,
	IKernelPendingCommands pendingCommands,
	Action<WireCommand, WirePayloadType> sendCommand,
	ILogger log)
{
	private readonly Dictionary<ulong, CommittedBatch> _pendingBatches = [];

	public void Clear() => _pendingBatches.Clear();

	public void OnCheckpointRestored(GameCheckpoint checkpoint)
	{
		foreach (var pair in new List<KeyValuePair<ulong, CommittedBatch>>(_pendingBatches))
		{
			if (pair.Value.RunEpoch != checkpoint.RunEpoch || pair.Key <= checkpoint.GlobalRevision)
			{
				_pendingBatches.Remove(pair.Key);
			}
		}
		Drain();
	}

	public void Receive(ulong sender, CommittedBatchEnvelope envelope)
	{
		var currentEpoch = checkpoints.CurrentRunEpoch;
		var batch = KernelWireMapper.FromWireBatch(envelope.Batch, currentEpoch);
		if (batch.RunEpoch.Value != currentEpoch.Value)
		{
			// A batch from a run the host has not announced yet is expected: the
			// announcement and the batch travel on different paths (measured 14 ms
			// apart on 2026-11-22), and the run's checkpoint carries the state that
			// supersedes it. Only a batch from an OLDER run is a violation worth a
			// warning; applying a newer one before the announcement is exactly what
			// the epoch guard exists to prevent (2026-11-27: five such drops while a
			// joining member was still entering the host's first run-2 world).
			if (batch.RunEpoch.Value > currentEpoch.Value)
			{
				return;
			}

			log.LogWarning("Batch from {Sender} has epoch {Epoch}; current is {Current} — dropped.",
				sender, batch.RunEpoch.Value, currentEpoch.Value);
			return;
		}

		// This guest's own command has been judged (audit row I5): the window closes at
		// RECEIPT, before the revision guard below, because the host answers a re-report
		// with the ORIGINAL batch — a revision this side may already hold.
		if (batch.Actor.Value == session.LocalSteamId)
		{
			pendingCommands.ClearCommitted(batch.OperationId.Value);
		}

		var expected = checkpoints.CurrentGlobalRevision + 1;
		if (batch.GlobalRevision > expected)
		{
			log.LogWarning("Batch from {Sender} creates a revision gap: expected {Expected}, received {Received} — buffering and requesting range.",
				sender, expected, batch.GlobalRevision);
			_pendingBatches[batch.GlobalRevision] = batch;
			RequestRange(expected, batch.GlobalRevision - 1);
			return;
		}

		ApplyBatchAndDrain(batch, sender);
	}

	private void ApplyBatchAndDrain(CommittedBatch batch, ulong sender)
	{
		if (batch.GlobalRevision < checkpoints.CurrentGlobalRevision + 1)
		{
			return;
		}

		var result = batches.Apply(batch);
		if (!result.Success)
		{
			log.LogWarning("Applying batch from {Sender} failed: {Message}", sender, result.Error);
			return;
		}

		log.LogDebug("Applied kernel batch {Operation} revision {Revision} from {Sender}.",
			batch.OperationId.Value, batch.GlobalRevision, sender);

		Drain();
	}

	private void Drain()
	{
		while (_pendingBatches.TryGetValue(checkpoints.CurrentGlobalRevision + 1, out var next))
		{
			_pendingBatches.Remove(checkpoints.CurrentGlobalRevision + 1);
			var nextResult = batches.Apply(next);
			if (!nextResult.Success)
			{
				log.LogWarning("Applying buffered kernel batch {Operation} revision {Revision} failed: {Message}",
					next.OperationId.Value, next.GlobalRevision, nextResult.Error);
				break;
			}

			log.LogDebug("Applied buffered kernel batch {Operation} revision {Revision}.",
				next.OperationId.Value, next.GlobalRevision);
		}
	}

	private void RequestRange(ulong start, ulong end) =>
		sendCommand(new WireCommand
		{
			Kind = WireCommandKind.RangeRequest,
			RangeStart = start,
			RangeEnd = end,
		}, WirePayloadType.RangeRequestCommand);
}
