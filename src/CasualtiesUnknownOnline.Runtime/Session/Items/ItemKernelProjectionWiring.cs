using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session.ProjectionHealth;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// The item domain's kernel-batch wiring: one owner for HOW a committed batch, a
/// restored checkpoint and an arriving item stream reach the item projections,
/// which role sees which half, and for un-wiring all of it again.
///
/// Split out of <see cref="ItemService"/> along the seam the architecture
/// watchlist named (the facade keeps the world-item table and the public
/// <c>IItemControl</c> surface): a host projects the batches it accepted from the
/// peers and rebuilds the carried arbitration table with them, a guest projects
/// the batches it replayed, and the projection-health registration here is what
/// makes a failed projection recoverable from the kernel instead of leaving the
/// domain silently stale.
/// </summary>
internal sealed class ItemKernelProjectionWiring : IDisposable
{
	private readonly ISessionControl _session;
	private readonly ItemKernelAuthority _kernelAuthority;
	private readonly KernelBatchItemProjection _kernelBatchProjection;
	private readonly ItemSnapshotStreamReceiver _streamReceiver;
	private readonly ProjectionHealthCoordinator _projectionHealth;
	private readonly RestoredWorldItemSet _restoredWorldItems;
	private readonly ItemArbitration _arbitration;
	private readonly IKernelProtocolControl _kernelProtocol;
	private readonly Action<IReadOnlyList<WireItemMoveEntry>> _fireItemMoves;
	private RunEpoch _ownerEpoch;
	private ulong _localRunOwner;

	internal ItemKernelProjectionWiring(
		ISessionControl session,
		ILogger log,
		ItemKernelAuthority kernelAuthority,
		KernelBatchItemProjection kernelBatchProjection,
		ItemSnapshotService snapshots,
		ProjectionHealthCoordinator projectionHealth,
		RestoredWorldItemSet restoredWorldItems,
		ItemArbitration arbitration,
		IKernelProtocolControl kernelProtocol,
		Action<IReadOnlyList<WireItemMoveEntry>> fireItemMoves)
	{
		_session = session;
		_kernelAuthority = kernelAuthority;
		_kernelBatchProjection = kernelBatchProjection;
		_projectionHealth = projectionHealth;
		_restoredWorldItems = restoredWorldItems;
		_arbitration = arbitration;
		_kernelProtocol = kernelProtocol;
		_fireItemMoves = fireItemMoves;
		_streamReceiver = new ItemSnapshotStreamReceiver(
			session,
			kernelAuthority,
			log,
			items => snapshots.FireItemSnapshotReceived(session.HostSteamId, items),
			snapshots.FireWorldItemsSnapshotReceived);

		kernelAuthority.ExternalBatchCommitted += OnExternalBatchCommitted;
		kernelAuthority.BatchApplied += OnBatchApplied;
		kernelAuthority.CheckpointRestored += OnCheckpointRestored;
		session.LocalSceneReported += OnLocalSceneReported;
		session.HostOpened += OnHostOpened;
		kernelProtocol.ItemStateStreamReceived += OnItemStateStreamReceived;
		kernelProtocol.ItemMovesReceived += OnItemMovesReceived;
		projectionHealth.Register(new ProjectionDomain("items", RebuildProjection, () => kernelAuthority.CurrentGlobalRevision));
	}

	public void Dispose()
	{
		_kernelAuthority.ExternalBatchCommitted -= OnExternalBatchCommitted;
		_kernelAuthority.BatchApplied -= OnBatchApplied;
		_kernelAuthority.CheckpointRestored -= OnCheckpointRestored;
		_session.LocalSceneReported -= OnLocalSceneReported;
		_session.HostOpened -= OnHostOpened;
		_kernelProtocol.ItemStateStreamReceived -= OnItemStateStreamReceived;
		_kernelProtocol.ItemMovesReceived -= OnItemMovesReceived;
	}

	/// <summary>
	/// A host-originated native transition already wrote the scene: only the
	/// rebuildable world table must converge, and without raising the adapter
	/// events a peer's replay would raise.
	/// </summary>
	internal void ApplyWorldTableOnly(CommittedBatch batch) => _kernelBatchProjection.ApplyWorldTableOnly(batch);

	/// <summary>Session ended: a half-received stream must not be resumed into the next lobby.</summary>
	internal void ResetStream() => _streamReceiver.Reset();

	/// <summary>Host/solo: the accepted batch is projected here as well — the host's own arbitration table is a projection of the same kernel the guests replay.</summary>
	private void OnExternalBatchCommitted(CommittedBatch batch)
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		_projectionHealth.Run("items", batch.GlobalRevision, () =>
		{
			_kernelBatchProjection.Apply(batch);
			if (!OnlyWorldPlacements(batch.Events))
			{
				_arbitration.RebuildCarriedTableFromKernel();
			}
		});
	}

	// Filling a loose bag used to rebuild every player's carried tree twice per
	// child. Both the spawn and its world-to-world placement leave custody alone.
	internal static bool OnlyWorldPlacements(IReadOnlyList<GameEvent> events)
	{
		foreach (var change in events)
		{
			if (change is not (ItemSpawnedEvent { Location.Kind: ItemLocationKind.World }
				or ItemRelocatedEvent { OldLocation.Kind: ItemLocationKind.World, NewLocation.Kind: ItemLocationKind.World }))
			{
				return false;
			}
		}
		return events.Count != 0;
	}

	/// <summary>Guest: a batch broadcast by the host was replayed into the local kernel — the items and the heater conversion it carries are surfaced here.</summary>
	private void OnBatchApplied(CommittedBatch batch)
	{
		if (_session.Role != SessionRole.Guest)
		{
			return;
		}

		_projectionHealth.Run("items", batch.GlobalRevision, () =>
		{
			_kernelBatchProjection.Apply(batch);
			_kernelBatchProjection.FireCookedEventFromBatch(batch);
		});
	}

	private void OnLocalSceneReported(SceneStateType state)
	{
		if (state == SceneStateType.InWorld && _session.Role != SessionRole.Guest
			&& (_localRunOwner == 0 || _ownerEpoch != _kernelAuthority.CurrentRunEpoch))
		{
			_ownerEpoch = _kernelAuthority.CurrentRunEpoch;
			_localRunOwner = _session.LocalSteamId;
		}
	}

	private void OnHostOpened()
	{
		// A solo Continue can already have a live body when IP hosting replaces its Steam identity.
		var owner = _session.LocalSteamId;
		if (_session.LocalInWorld && _ownerEpoch == _kernelAuthority.CurrentRunEpoch
			&& _localRunOwner != 0 && owner != 0 && owner != _localRunOwner
			&& _kernelAuthority.TryReassignOwner(owner, _localRunOwner, owner, _arbitration.RebuildCarriedTableFromKernel, out _))
		{
			_localRunOwner = owner;
		}
	}

	private void OnCheckpointRestored(GameCheckpoint checkpoint)
	{
		_ownerEpoch = checkpoint.RunEpoch;
		_localRunOwner = _session.Role == SessionRole.Guest ? 0 : _session.LocalSteamId;
		if (_session.Role != SessionRole.Guest)
		{
			// Host/solo: the archive's world items ARE this world's item set — the layer
			// that follows is regenerated from the restored baseline, so the generation
			// reconciles its objects against these ids (RestoredWorldItemSet). A
			// layer-end cut never gets here: the restore applier cancels the expectation.
			//
			// The counters a restore resumes are NOT seeded here: a checkpoint is only one
			// of the two places an archive writes instance ids (the character files are the
			// other), so the rule runs where both are in hand — the restore applier, through
			// IRestoredItemIdSeed, before the generation below can allocate.
			_projectionHealth.Run("items", checkpoint.GlobalRevision, () => _restoredWorldItems.ArmForRestoredCut(checkpoint, _kernelBatchProjection));
			return;
		}

		_projectionHealth.Run("items", checkpoint.GlobalRevision, () => _kernelBatchProjection.Rebuild(checkpoint));
	}

	/// <summary>The projection-health recovery path: rebuild from the live kernel read model, and on a host re-derive the arbitration table with it.</summary>
	private void RebuildProjection()
	{
		_kernelBatchProjection.RebuildFromKernel();
		if (_session.Role == SessionRole.Host)
		{
			_arbitration.RebuildCarriedTableFromKernel();
		}
	}

	private void OnItemMovesReceived(IReadOnlyList<WireItemMoveEntry> moves)
	{
		if (_session.Role != SessionRole.Guest)
		{
			return;
		}

		_fireItemMoves(moves);
	}

	private void OnItemStateStreamReceived(WirePayloadType payloadType, WireStateStream stream) =>
		_streamReceiver.Handle(_session.HostSteamId, payloadType, stream);
}
