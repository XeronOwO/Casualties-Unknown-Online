using System;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Bridges the one existing Stage 3 operation to its checked patient body.</summary>
internal sealed class OrganicAmputationExchange(ISessionControl session, PlayerCharacterAccess access, ITimeSource time, ProstheticRemovalExchange patient, ILogger log)
{
	internal bool IsCurrent(OtherMedicalOperationSession operation) => operation.OrganicCut is { } cut
		&& WorldReportGeneration.Relate(patient.CurrentGeneration, cut.Generation) == WorldGenerationRelation.Current;

	internal void HandleReceipt(ulong from, OtherMedicalOperationSession operation, ProstheticRemovalResultMsg msg,
		Action<OtherMedicalOperationSession, MedicalOperationTerminalReason> terminate,
		Action<ulong, ProstheticRemovalResultMsg> receive)
	{
		if (Commit(from, operation, msg) is not { } kept)
		{
			return;
		}

		var cut = operation.OrganicCut!;
		if (!kept)
		{
			log.LogWarning("[MedicalOps3] organic cut {OperationId} step {Sequence} returned no storable patient result.", msg.OperationId, msg.Sequence);
		}

		if (!kept || cut.Committed || PendingCancellation(cut))
		{
			terminate(operation, cut.Committed ? MedicalOperationTerminalReason.Completed : MedicalOperationTerminalReason.Cancelled);
		}
		else
		{
			Dispatch(operation, receive);
		}
	}

	internal bool Cancel(OtherMedicalOperationSession operation)
	{
		var cut = operation.OrganicCut!;
		if (cut.FinalExposure.HasValue)
		{
			return false;
		}

		cut.Closing = true;
		return cut.Outstanding is null && PendingCancellation(cut);
	}

	private static bool PendingCancellation(OrganicAmputationProgress cut) =>
		cut.Closing && cut.FinalExposure is null && cut.Exposure <= cut.AppliedExposure;

	internal bool Record(OtherMedicalOperationSession operation, MedicalOperationUpdateMsg msg)
	{
		var cut = operation.OrganicCut!;
		if (cut.Closing || !IsCurrent(operation) || !access.IsInWorld(operation.Target) || !access.IsInWorld(operation.Operator)
			|| !patient.HoldsTool(operation) || !Finite(msg.Value1) || !Finite(msg.Value2) || !Finite(msg.Value3)
			|| msg.Value1 < cut.Progress || msg.Value1 > 1f || msg.Value2 < cut.Exposure
			|| (msg.Flag1 ? msg.Value1 != 1f || msg.Value3 < msg.Value2 : msg.Value3 != 0f))
		{
			return false;
		}

		cut.Progress = msg.Value1;
		cut.Exposure = msg.Value2;
		cut.FinalExposure = msg.Flag1 ? msg.Value3 : null;
		cut.Closing = msg.Flag1;
		operation.LastUpdateMs = time.NowMs;
		return true;
	}

	internal void Dispatch(OtherMedicalOperationSession operation, Action<ulong, ProstheticRemovalResultMsg> receive)
	{
		var cut = operation.OrganicCut!;
		if (cut.Outstanding is not null || (cut.FinalExposure is null && cut.Exposure <= cut.AppliedExposure))
		{
			return;
		}

		var instruction = new ProstheticRemovalInstructionMsg
		{
			OperationId = operation.OperationId,
			BodyCheckId = cut.CheckId,
			Generation = cut.Generation,
			Sequence = ++cut.Sequence,
			OrganicExposure = cut.Exposure,
			OrganicTerminalExposure = cut.FinalExposure,
		};
		cut.Outstanding = instruction;
		if (operation.Target == session.LocalSteamId)
		{
			receive(operation.Target, patient.ApplyInstruction(instruction));
		}
		else
		{
			patient.SendGrant(operation.Target, instruction);
		}
	}

	private bool? Commit(ulong from, OtherMedicalOperationSession operation, ProstheticRemovalResultMsg receipt)
	{
		if (operation.OrganicCut is not { Outstanding: { } instruction } cut || from != operation.Target || !IsCurrent(operation)
			|| !access.IsInWorld(from) || receipt.BodyCheckId != cut.CheckId || receipt.Sequence != instruction.Sequence)
		{
			return null;
		}

		var exposure = instruction.OrganicExposure!.Value;
		var merged = access.GetCharacterData(from) is { } current
			? instruction.OrganicTerminalExposure is { } terminal
				? OrganicAmputationResult.Merge(current, operation.LimbIndex, receipt.Limbs, terminal - exposure, cut.Rules)
				: OrganicAmputationResult.MergeExposure(current, operation.LimbIndex, receipt.Limbs, exposure - cut.AppliedExposure, cut.Rules)
			: null;
		cut.Outstanding = null;
		if (merged is null)
		{
			return false;
		}
		access.SaveCharacterData(from, merged);
		if (!ReferenceEquals(access.GetCharacterData(from), merged))
		{
			return false;
		}

		cut.AppliedExposure = exposure;
		cut.Committed = instruction.OrganicTerminalExposure.HasValue;
		operation.Progress = cut.Committed ? 1f : cut.Progress;
		return true;
	}

	private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
