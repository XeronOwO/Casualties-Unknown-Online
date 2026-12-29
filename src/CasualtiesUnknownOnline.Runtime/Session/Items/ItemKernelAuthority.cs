using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Entities;
using CasualtiesUnknownOnline.GameState.Domains.Fluids;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.GameState.Domains.World;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Networking;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// Phase B item authority: the host's kernel-backed item fact store. Every
/// persistent item mutation on the host is expressed as a typed kernel command;
/// the old <see cref="WorldItemTable"/> and transfer table become projections
/// that are updated only after an accepted batch. The authority owns the
/// deterministic kernel, the run epoch, and the operation-id counter.
/// </summary>
public sealed class ItemKernelAuthority(ILogger<ItemKernelAuthority> log, ITransportIdentity? identity = null)
	: IKernelItemFacts, IKernelCommandExecution, IKernelCheckpointSource, IKernelBatchApplication, ISessionReset
{
	private readonly ILogger<ItemKernelAuthority> _log = log;
	private GameStateKernel _kernel = new(new RunEpoch(1));
	internal RecipeProgress Recipes { get; } = new();
	internal StartingGifts Gifts { get; } = new(identity);

	/// <summary>The kernel store owns the run epoch; a restored checkpoint re-identifies the run.</summary>
	private RunEpoch _runEpoch => _kernel.RunEpoch;
	private ulong _nextOperation = 1;


	/// <summary>Start a fresh authority epoch after a session/run reset.</summary>
	public void ResetSessionState()
	{
		Recipes.Restore(null);
		Gifts.Restore(null);
		_kernel = new GameStateKernel(new RunEpoch(_kernel.RunEpoch.Value + 1));
		_nextOperation = 1;
	}

	/// <summary>Raised after any accepted kernel batch commits. The Phase C protocol service broadcasts this to guests.</summary>
	public event Action<CommittedBatch>? BatchCommitted;

	/// <summary>Raised after a kernel batch committed through the external wire-command entry point. Used by host projections to refresh local state without double-projecting local native writes.</summary>
	public event Action<CommittedBatch>? ExternalBatchCommitted;

	/// <summary>Raised after a remote/replay batch is applied to this authority's kernel (guest side).</summary>
	public event Action<CommittedBatch>? BatchApplied;

	/// <summary>Raised after a checkpoint restore replaces the kernel state.</summary>
	public event Action<GameCheckpoint>? CheckpointRestored;

	// ===== Query =====

	public ItemState? FindItem(ulong instanceId) => _kernel.FindItem(instanceId);

	public IReadOnlyDictionary<ulong, ItemState> QueryItems() => _kernel.QueryItems();

	public RunState? QueryRun() => _kernel.QueryRun();

	public WorldEntityState? QueryWorldEntities() => _kernel.QueryWorldEntities();

	public PlayerStateTable? QueryPlayers() => _kernel.QueryPlayers();

	public EnemyStateTable? QueryEnemies() => _kernel.QueryEnemies();

	public FluidStateTable? QueryFluids() => _kernel.QueryFluids();

	public GameCheckpoint CreateCheckpoint() => _kernel.CreateCheckpoint();

	public RestoreResult Restore(GameCheckpoint checkpoint)
	{
		var result = _kernel.Restore(checkpoint);
		if (!result.Success)
		{
			return result;
		}

		RestoreSequence++;
		CheckpointRestored?.Invoke(checkpoint);
		return result;
	}

	/// <summary>Replay/guest side: apply an already-committed batch idempotently.</summary>
	public ApplyResult Apply(CommittedBatch batch)
	{
		if (batch.RunEpoch == _runEpoch && batch.GlobalRevision <= _kernel.GlobalRevision)
		{
			return ApplyResult.Ok();
		}

		var result = _kernel.Apply(batch);
		if (!result.Success)
		{
			return result;
		}

		BatchApplied?.Invoke(batch);
		return result;
	}

	/// <summary>The current authoritative global revision.</summary>
	public ulong CurrentGlobalRevision => _kernel.GlobalRevision;

	/// <summary>
	/// WHICH restore produced the kernel state this authority holds: bumped by every
	/// successful <see cref="Restore"/>, 0 while the kernel was never restored.
	///
	/// It is the identity of a restore ATTEMPT. The restore's live-world halves are
	/// not written at the Continue click — they are armed here and written later (the
	/// world-fact tables and the adapter's native handover at the world-entry seam, the
	/// restored world-item set at the generation reconcile) — so every arm stamps
	/// itself with this value when it is armed, and the save layer's restore account
	/// (<c>WorldRestoreAudit</c>) is opened with the same value. A contribution that
	/// reaches an account opened for a LATER attempt is then attributable to the
	/// attempt that armed it instead of being counted toward the new one.
	///
	/// The counter is per authority (one per process) and counts ATTEMPTS, not
	/// archives: restoring the same snapshot twice makes two different writes into the
	/// live world, so the two must not share an identity. It is deliberately NOT reset
	/// by <see cref="ResetSessionState"/> — it only has to distinguish attempts, and a
	/// counter that restarted would let a previous session's straggler collide with the
	/// next session's first restore. A peer's checkpoint cannot move it either: the
	/// wire checkpoint path is guest-only, and a guest never opens a restore account
	/// (<c>RunSaveCoordinator.OnContinueRequested</c> refuses one).
	/// </summary>
	public ulong RestoreSequence { get; private set; }

	// ===== World items (layer boundary) =====

	/// <summary>
	/// Host only: a new layer is generating — every world-rooted item of the
	/// previous layer is gone with its scene, so the authoritative kernel drops
	/// them. Carried items (and their contents) cross the boundary untouched.
	/// The committed batch travels to the guests, so their replay kernels reset
	/// at the same boundary.
	/// </summary>
	public bool TryResetWorldItems(ulong actor, out CommittedBatch? batch, out Rejection? rejection)
	{
		var command = new ResetWorldItemsCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.HostOnly);
		return TryExecute(command, actor, "reset-world-items", out batch, out rejection);
	}

	// ===== Spawn =====

	public bool TrySpawn(ulong actor, ItemIdentity identity, ItemLocation location, CharacterItemMsg item, out CommittedBatch? batch, out Rejection? rejection,
		float velocityX = 0f, float velocityY = 0f, float rotation = 0f, bool freshItemDrop = false, float angularVelocity = 0f)
	{
		var command = new SpawnItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.TriggerObservedHostCommitted,
			identity,
			location,
			0,
			ToKernelData(item),
			velocityX,
			velocityY,
			rotation,
			freshItemDrop,
			angularVelocity);
		return TryExecute(command, actor, "spawn", out batch, out rejection);
	}

	public bool TrySpawnCarried(ulong actor, ulong itemId, string definitionId, CharacterItemMsg item, out CommittedBatch? batch, out Rejection? rejection)
	{
		var command = new SpawnItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.TriggerObservedHostCommitted,
			new ItemIdentity(itemId, definitionId),
			ItemLocation.Carried(new ActorId(actor)),
			0,
			ToKernelData(item));
		return TryExecute(command, actor, "carried-spawn", out batch, out rejection);
	}

	// ===== Location transitions =====

	public bool TryPickup(ulong actor, ulong itemId, ActorId newOwner, out CommittedBatch? batch, out Rejection? rejection, int? landingSlot = null)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new PickUpItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			itemId,
			newOwner,
			current.Value.Revision)
		{ LandingSlot = landingSlot };
		return TryExecute(command, actor, "pickup", out batch, out rejection);
	}

	/// <summary>Whether the member's own row says it carries the item — the custody question, answered by the authority itself.</summary>
	public bool OwnsCarriedItem(ulong steamId, ulong itemId) =>
		ItemCustodyRows.OwnsCarried(_kernel.QueryItems(), steamId, itemId);

	/// <summary>Whether the authority's row says this item is lying in the world (the ground hand-over's premise).</summary>
	public bool IsWorldItem(ulong itemId) =>
		ItemCustodyRows.IsInWorld(_kernel.QueryItems(), itemId);

	public bool TryDrop(ulong actor, ulong itemId, ItemLocation newLocation, CharacterItemMsg? item, out CommittedBatch? batch, out Rejection? rejection,
		float velocityX = 0f, float velocityY = 0f, float rotation = 0f, float angularVelocity = 0f)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new DropItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			itemId,
			newLocation,
			current.Value.Revision,
			item is null ? null : ToKernelData(item),
			velocityX, velocityY, rotation, angularVelocity);
		return TryExecute(command, actor, "drop", out batch, out rejection);
	}

	public bool TryDestroy(ulong actor, ulong itemId, TerminalKind kind, out CommittedBatch? batch, out Rejection? rejection)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new DestroyItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.HostOnly,
			itemId,
			kind,
			current.Value.Revision);
		return TryExecute(command, actor, "destroy", out batch, out rejection);
	}

	// ===== Cook =====

	public bool TryCook(ulong actor, ulong sourceItemId, ItemIdentity cookedIdentity, ItemLocation cookedLocation, CharacterItemMsg? cookedItem, out CommittedBatch? batch, out Rejection? rejection)
	{
		// Accept-first: the source may not have entered the kernel yet (the host
		// cooker is a native observation). Missing sources are ignored by the
		// domain; the cooked product still commits.
		var source = _kernel.FindItem(sourceItemId);
		var command = new CookItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.HostOnly,
			source?.Identity ?? new ItemIdentity(sourceItemId, ""),
			cookedIdentity,
			cookedLocation,
			cookedItem is null ? null : ToKernelData(cookedItem),
			source?.Revision ?? 0);
		return TryExecute(command, actor, "cook", out batch, out rejection);
	}

	// ===== State updates =====

	public bool TryUpdateState(ulong actor, ulong itemId, CharacterItemMsg item, out CommittedBatch? batch, out Rejection? rejection)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new UpdateItemStateCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			itemId,
			ToKernelData(item),
			current.Value.Revision);
		return TryExecute(command, actor, "update-state", out batch, out rejection);
	}

	public bool TryTransfer(ulong actor, ulong itemId, ActorId newOwner, CharacterItemMsg? item, out CommittedBatch? batch, out Rejection? rejection)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new TransferItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			itemId,
			newOwner,
			item is null ? null : ToKernelData(item),
			current.Value.Revision);
		return TryExecute(command, actor, "transfer", out batch, out rejection);
	}

	/// <summary>
	/// Replace a connection and move its whole ownership tree at one revision.
	/// </summary>
	internal bool TryReassignOwner(ulong actor, ulong oldOwner, ulong newOwner, Action rebuild, out int moved)
	{
		moved = 0;
		if (oldOwner == 0 || newOwner == 0 || oldOwner == newOwner || oldOwner == actor)
		{
			return false;
		}

		var host = new ActorId(actor);
		var commands = new List<GameCommand>();
		var players = QueryPlayers()?.Players;
		var source = players?.FirstOrDefault(p => p.SteamId == oldOwner);
		if (actor != newOwner && players?.Any(p => p.SteamId == actor) != true)
		{
			commands.Add(new UpdatePlayerStatusCommand(NextOperation(), host, _runEpoch, AuthorityKind.HostOnly, new(actor, true, true)));
		}
		if (players?.Any(p => p.SteamId == newOwner) != true)
		{
			var destination = source is null ? new PlayerState(newOwner, true, true)
				: source.WithCarry(null, null) with { SteamId = newOwner };
			commands.Add(new UpdatePlayerStatusCommand(NextOperation(), host, _runEpoch, AuthorityKind.HostOnly, destination));
		}

		var rosterCount = commands.Count;
		foreach (var row in QueryItems().Values)
		{
			if (row.Location.Owner.Value == oldOwner && row.Location.Kind is ItemLocationKind.Carried or ItemLocationKind.Contained or ItemLocationKind.Applied)
			{
				commands.Add(new ReassignItemOwnerCommand(NextOperation(), host, _runEpoch, AuthorityKind.HostOnly,
					row.Identity.InstanceId, new(oldOwner), new(newOwner), row.Revision));
			}
		}
		var itemCount = commands.Count - rosterCount;
		if (source is not null)
		{
			commands.Add(new RebindPlayerCommand(NextOperation(), host, _runEpoch, AuthorityKind.HostOnly, oldOwner, newOwner));
		}
		if (commands.Count == 0)
		{
			return true;
		}

		var command = new CompositeGameCommand(NextOperation(), host, _runEpoch, AuthorityKind.HostOnly, commands);
		if (!TryExecute(command, actor, "reassign-owner", out _, out _, rebuild))
		{
			return false;
		}
		moved = itemCount;
		_log.LogInformation("Re-keyed {Moved} item row(s) from transport {OldOwner} to {NewOwner}.", moved, oldOwner, newOwner);
		return true;
	}

	/// <summary>
	/// An item becomes the installed form of a limb component (the game's own
	/// <c>useLimbAction</c> turned it into a <c>SplintLimb</c> /
	/// <c>TourniquetScript</c>): a RELOCATION that keeps the instance id, which is
	/// the whole point of the applied family. The host calls this for a cross-player
	/// apply it committed from the affected side's outcome, and executes it from the
	/// wire for the applying client's own limb.
	/// </summary>
	public bool TryApplyLimb(ulong actor, ulong itemId, ActorId owner, int limbIndex, CharacterItemMsg? item, out CommittedBatch? batch, out Rejection? rejection)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new ApplyLimbItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			itemId,
			owner,
			limbIndex,
			current.Value.Revision,
			item is null ? null : ToKernelData(item));
		return TryExecute(command, actor, "apply-limb", out batch, out rejection);
	}

	/// <summary>
	/// The counterpart: the applied item comes off the limb it is installed on and is
	/// CARRIED by <paramref name="newOwner"/> — usually the operator who removed it,
	/// which is why the destination is its own operand. One relocation, one id: the
	/// removal is a move, never a mint.
	/// </summary>
	public bool TryRemoveLimb(ulong actor, ulong itemId, ActorId appliedOwner, int limbIndex, ActorId newOwner, CharacterItemMsg? item, out CommittedBatch? batch, out Rejection? rejection)
	{
		var current = _kernel.FindItem(itemId);
		if (current is null)
		{
			rejection = Rejection.Of(RejectionReason.UnknownAggregate, $"item {itemId} does not exist");
			batch = null;
			return false;
		}

		var command = new RemoveLimbItemCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			itemId,
			appliedOwner,
			limbIndex,
			newOwner,
			current.Value.Revision,
			item is null ? null : ToKernelData(item));
		return TryExecute(command, actor, "remove-limb", out batch, out rejection);
	}

	/// <summary>
	/// WHICH item the limb component is, asked the one way the model records it: the
	/// item row installed on that limb whose definition is the component's own
	/// template. The limb row says the component is there; this row says which item it
	/// is — a limb component with no such row is the divergence the caller names
	/// rather than guesses at, and the definition is what separates a splint from a
	/// tourniquet on one limb.
	/// </summary>
	public ItemState? FindAppliedLimbItem(ActorId owner, int limbIndex, string definitionId)
	{
		foreach (var item in _kernel.QueryItems().Values)
		{
			if (item.Location.Kind == ItemLocationKind.Applied
				&& item.Location.Owner == owner
				&& item.Location.LimbIndex == limbIndex
				&& item.Identity.DefinitionId == definitionId)
			{
				return item;
			}
		}

		return null;
	}

	/// <summary>Commit the container's own data and its child locations as one batch.</summary>
	public bool TrySyncContainerFacts(ulong actor, CharacterItemMsg parent, out CommittedBatch? batch, out Rejection? rejection)
	{
		var command = new SyncContainerItemsCommand(
			NextOperation(),
			new ActorId(actor),
			_runEpoch,
			AuthorityKind.OwnerPredictedHostValidated,
			new ItemIdentity(parent.InstanceId, parent.ItemId),
			ToKernelData(parent),
			ContainerSyncReport.ChildrenOf(parent));
		var dropped = ContainerSyncReport.FindDropped(parent.InstanceId, command.Children, this);
		var accepted = TryExecute(command, actor, "container-sync", out batch, out rejection);
		if (accepted)
		{
			ContainerSyncReport.LogDropped(_log, parent.InstanceId, dropped);
		}

		return accepted;
	}

	// ===== Kernel convenience entry points (used by craft/tests) =====

	public void ObserveSpawn(ulong actor, ulong itemId, string definitionId, float x, float y) =>
		ObserveSpawn(actor, itemId, definitionId, ItemLocation.World(x, y));

	public void ObserveSpawn(ulong actor, ulong itemId, string definitionId, ItemLocation location)
	{
		var msg = new CharacterItemMsg { ItemId = definitionId, SlotIndex = -1 };
		TrySpawn(actor, new ItemIdentity(itemId, definitionId), location, msg, out _, out _);
	}

	public void ObserveCarriedSpawn(ulong actor, ulong itemId, string definitionId)
	{
		var msg = new CharacterItemMsg { ItemId = definitionId, SlotIndex = -1 };
		TrySpawnCarried(actor, itemId, definitionId, msg, out _, out _);
	}

	public void ObservePickup(ulong actor, ulong itemId) => TryPickup(actor, itemId, new ActorId(actor), out _, out _);

	public void ObserveDrop(ulong actor, ulong itemId, float x, float y, ulong parentItemId) =>
		TryDrop(actor, itemId, ItemLocation.World(x, y, parentItemId), null, out _, out _);

	public void ObserveDestroy(ulong actor, ulong itemId, TerminalKind kind = TerminalKind.Destroyed) =>
		TryDestroy(actor, itemId, kind, out _, out _);

	// ===== Diagnostics / projection hooks =====

	/// <summary>Convert a kernel item state back to the wire/save-shaped projection.</summary>
	public static CharacterItemMsg ToCharacterItem(ItemState state) => ItemKernelCodec.ToCharacterItem(state);

	/// <summary>Convert a wire item message to the kernel-owned payload.</summary>
	public static ItemData ToKernelData(CharacterItemMsg item) => ItemKernelCodec.ToKernelData(item);

	private OperationId NextOperation() => new(_nextOperation++);

	/// <summary>
	/// Execute a host-originated typed kernel command without the wire-command
	/// external-projection hook. Used by non-item host domains that need to
	/// commit journal/result facts through the same authority.
	/// </summary>
	internal RunEpoch CurrentRunEpoch => _runEpoch;

	RunEpoch IKernelCheckpointSource.CurrentRunEpoch => _runEpoch;
	int? IKernelCheckpointSource.CurrentLayerIndex => QueryRun()?.LayerIndex;
	public bool TryGetCommitted(OperationId operation, out CommittedBatch batch) => _kernel.TryGetCommitted(operation, out batch);

	internal OperationId NextOperationId() => NextOperation();

	internal bool TryExecuteHostCommand(GameCommand command, ulong actor, string label, out CommittedBatch? batch, out Rejection? rejection, Action? beforePublish = null) =>
		TryExecute(command, actor, label, out batch, out rejection, beforePublish);

	/// <summary>
	/// Execute an externally supplied typed kernel command (e.g. decoded from a
	/// Phase C CommandEnvelope). This is the host's generic command entry point.
	/// </summary>
	public bool TryExecuteCommand(GameCommand command, ulong actor, out CommittedBatch? batch, out Rejection? rejection)
	{
		var previous = CurrentGlobalRevision;
		if (!TryExecute(command, actor, "wire-command", out batch, out rejection))
		{
			return false;
		}

		if (batch!.GlobalRevision > previous)
		{
			ExternalBatchCommitted?.Invoke(batch);
		}
		return true;
	}

	private bool TryExecute(GameCommand command, ulong actor, string label, out CommittedBatch? batch, out Rejection? rejection, Action? beforePublish = null)
	{
		var previous = CurrentGlobalRevision;
		if (command is PickUpItemCommand pickup && !Gifts.AllowsPickup(pickup.InstanceId, actor, pickup.NewOwner.Value))
		{
			batch = null;
			rejection = Rejection.Of(RejectionReason.NotAuthorized, "This starting gift belongs to another player.");
			return false;
		}

		var decision = _kernel.Execute(command, new CommandContext(_runEpoch, new ActorId(actor)));
		if (!decision.IsAccepted)
		{
			batch = null;
			rejection = decision.Rejection;
			_log.LogWarning("Item kernel authority {Label} rejected: {Reason} ({Message})",
				label, rejection!.Reason, rejection.Message);
			return false;
		}

		batch = decision.Batch;
		rejection = null;
		if (batch!.GlobalRevision <= previous)
		{
			return true;
		}
		// Complete the host's paired projection before participants act on the result.
		if (command is PickUpItemCommand collected)
		{
			Gifts.Collected(collected.InstanceId);
		}

		beforePublish?.Invoke();
		BatchCommitted?.Invoke(batch!);
		return true;
	}
}
