using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Host-side command authority for journal-only player-interaction result
/// events. It uses the shared <see cref="ItemKernelAuthority"/> kernel/operation
/// counter without expanding that class past the architecture line gate.
/// </summary>
internal sealed class PlayerInteractionResultAuthority(ItemKernelAuthority kernelAuthority)
{
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;

	public bool TryRecordPlayerInventoryTransfer(
		ulong actor,
		ulong fromSteamId,
		ulong toSteamId,
		PlayerInteractionItem item,
		ulong targetParentItemId,
		PlayerInventoryDestination destination,
		bool exactDestination,
		bool returned,
		out CommittedBatch? batch,
		out Rejection? rejection,
		ulong occupantId = 0) =>
		TryExecute(
			new RecordPlayerInventoryTransferCommand(
				_kernelAuthority.NextOperationId(),
				new ActorId(actor),
				_kernelAuthority.CurrentRunEpoch,
				PlayerInteractionAuthorityPolicy.ToKernelAuthority(PlayerInteractionAuthorityPolicy.Take),
				fromSteamId,
				toSteamId,
				item,
				targetParentItemId,
				destination,
				exactDestination,
				returned,
				occupantId),
			actor,
			"record-player-inventory-transfer",
			out batch,
			out rejection);

	public bool TryRecordPlayerHealResult(
		ulong actor,
		ulong healerSteamId,
		ulong targetSteamId,
		ulong itemInstanceId,
		bool itemDestroyed,
		float itemConditionAfter,
		int healedLimbIndex,
		PlayerInteractionHealth? health,
		IReadOnlyList<PlayerInteractionLimb> limbs,
		out CommittedBatch? batch,
		out Rejection? rejection,
		ulong operatorSteamId = 0) =>
		TryExecute(
			new RecordPlayerHealResultCommand(
				_kernelAuthority.NextOperationId(),
				new ActorId(actor),
				_kernelAuthority.CurrentRunEpoch,
				PlayerInteractionAuthorityPolicy.ToKernelAuthority(PlayerInteractionAuthorityPolicy.Heal),
				healerSteamId,
				targetSteamId,
				itemInstanceId,
				itemDestroyed,
				itemConditionAfter,
				healedLimbIndex,
				health,
				limbs, OperatorSteamId: operatorSteamId),
			actor,
			"record-player-heal-result",
			out batch,
			out rejection);

	public bool TryRecordPlayerItemUseResult(
		ulong actor,
		ulong userSteamId,
		ulong targetSteamId,
		ulong itemInstanceId,
		bool itemDestroyed,
		PlayerInteractionItem? itemAfter,
		PlayerInteractionItem? wornItem,
		PlayerInteractionHealth? health,
		IReadOnlyList<PlayerInteractionLimb> limbs,
		IReadOnlyList<PlayerInteractionLiquidStack> appliedDose,
		int limbIndex,
		IReadOnlyList<PlayerInteractionLiquidStack> drinkDose,
		bool targetEatsTheItem,
		bool targetRunsLimbAction,
		bool becameLimbComponent,
		out CommittedBatch? batch,
		out Rejection? rejection,
		ulong operatorSteamId = 0) =>
		TryExecute(
			new RecordPlayerItemUseResultCommand(
				_kernelAuthority.NextOperationId(),
				new ActorId(actor),
				_kernelAuthority.CurrentRunEpoch,
				PlayerInteractionAuthorityPolicy.ToKernelAuthority(PlayerInteractionAuthorityPolicy.Use),
				userSteamId,
				targetSteamId,
				itemInstanceId,
				itemDestroyed,
				itemAfter,
				wornItem,
				health,
				limbs,
				appliedDose,
				limbIndex,
				drinkDose,
				targetEatsTheItem,
				targetRunsLimbAction,
				becameLimbComponent, OperatorSteamId: operatorSteamId),
			actor,
			"record-player-item-use-result",
			out batch,
			out rejection);

	internal bool TryCommitBloodDraw(ulong host, ulong owner, ulong donor, PlayerInteractionItem filled, ulong bagRevision, float bloodAfter, Action beforePublish, ulong operatorSteamId = 0)
	{
		const AuthorityKind authority = AuthorityKind.HostOnly;
		var operation = _kernelAuthority.NextOperationId();
		var actor = new ActorId(host);
		var epoch = _kernelAuthority.CurrentRunEpoch;
		var id = filled.Identity.InstanceId;
		var update = new UpdateItemStateCommand(operation, actor, epoch, authority, id, filled.Data, bagRevision);
		var result = new RecordPlayerItemUseResultCommand(operation, actor, epoch, authority, owner, donor,
			id, false, filled, null, null, [], [], BloodDrawPlan.NativeLimbIndex, [],
			BloodVolumeAfterDraw: bloodAfter, BagRevision: bagRevision + 1, OperatorSteamId: operatorSteamId);
		var draw = new CompositeGameCommand(operation, actor, epoch, authority, [update, result]);
		return _kernelAuthority.TryExecuteHostCommand(draw, host, "blood-draw", out _, out _, beforePublish);
	}

	private bool TryExecute(
		GameCommand command,
		ulong actor,
		string label,
		out CommittedBatch? batch,
		out Rejection? rejection) =>
		_kernelAuthority.TryExecuteHostCommand(command, actor, label, out batch, out rejection);
}
