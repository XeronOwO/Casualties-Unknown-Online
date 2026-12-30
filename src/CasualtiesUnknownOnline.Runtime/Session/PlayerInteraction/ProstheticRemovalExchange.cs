using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Dispatches one native grant and verifies its result. Stage 3 still owns the session, claims and terminal.</summary>
internal sealed class ProstheticRemovalExchange(
	ISessionControl session,
	PacketSender sender,
	PlayerCharacterAccess access,
	MedicalTargetBodyGate bodyGate,
	ITimeSource time,
	ItemKernelAuthority kernelAuthority,
	ILogger log)
{
	private readonly KernelWorldGenerationSource _generation = new(kernelAuthority);
	internal const int NativeResultTimeoutMs = 6000;
	internal WorldReportGeneration? CurrentGeneration => _generation.Current;
	internal WorldGenerationMsg? Stamp() => _generation.Stamp();
	internal bool HoldsTool(OtherMedicalOperationSession operation) =>
		kernelAuthority.FindItem(operation.ItemInstanceId) is { } item
		&& ItemLocationChain.HolderOf(item, kernelAuthority.FindItem) == operation.ItemOwner;

	internal bool CanGrant(ulong actor, ulong target, MedicalOperationStartRequestMsg msg, CharacterItemMsg? originalItem,
		IEnumerable<OtherMedicalOperationSession> openSessions) =>
		CurrentGeneration is not null && msg.LimbIndex > 2
		&& !openSessions.Any(open => open.Kind == MedicalOperationKind.Amputation && open.Target == target && open.LimbIndex == msg.LimbIndex)
		&& access.GetCharacterData(actor) is { Health: { Alive: true, Conscious: true } }
		&& access.GetCharacterData(msg.Holder(actor)) is { } data
		&& OtherMedicalOperationStartValidator.TryValidate(data, msg, out _)
		&& CarriedItemUseTree.TryFind(data.Items, msg.ItemInstanceId, out var currentItem)
		&& currentItem.Condition > 0f && currentItem.ItemId == originalItem?.ItemId
		&& kernelAuthority.FindItem(msg.ItemInstanceId) is { } held
		&& ItemLocationChain.HolderOf(held, kernelAuthority.FindItem) == msg.Holder(actor);

	internal ProstheticRemovalInstructionMsg? CreateGrant(OtherMedicalOperationSession operation)
	{
		if (_generation.Stamp() is not { } generation)
		{
			return null;
		}

		operation.ProstheticGrantGeneration = generation;
		return new ProstheticRemovalInstructionMsg
		{
			OperationId = operation.OperationId,
			BodyCheckId = operation.ProstheticCheckId,
			Generation = generation,
		};
	}

	internal void SendGrant(ulong patient, ProstheticRemovalInstructionMsg instruction) =>
		sender.Send(patient, NetMsg.ProstheticRemovalInstruction, instruction, reliable: true);

	internal void HandleInstruction(ulong from, ProstheticRemovalInstructionMsg instruction)
	{
		if (session.Role == SessionRole.Guest && session.SessionActive && session.LocalInWorld
			&& from == session.HostSteamId && instruction.OperationId != 0
			&& WorldReportGeneration.Relate(CurrentGeneration, instruction.Generation) == WorldGenerationRelation.Current)
		{
			sender.Send(from, NetMsg.ProstheticRemovalResult, ApplyInstruction(instruction), reliable: true);
		}
	}

	internal ProstheticRemovalResultMsg ApplyInstruction(ProstheticRemovalInstructionMsg instruction) => new()
	{
		OperationId = instruction.OperationId,
		BodyCheckId = instruction.BodyCheckId,
		Sequence = instruction.Sequence,
		Limbs = (instruction.OrganicExposure.HasValue
			? bodyGate.ApplyCheckedOrganicCut(instruction)
			: bodyGate.ApplyCheckedRemoval(instruction.BodyCheckId))?.ToList() ?? [],
	};

	internal bool? Commit(ulong patient, OtherMedicalOperationSession operation, ProstheticRemovalResultMsg result)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive || !session.LocalInWorld || operation.Target != patient
			|| result.Sequence != 0 || result.BodyCheckId == 0 || result.BodyCheckId != operation.ProstheticCheckId
			|| WorldReportGeneration.Relate(CurrentGeneration, operation.ProstheticGrantGeneration) != WorldGenerationRelation.Current
			|| time.NowMs - operation.LastUpdateMs >= NativeResultTimeoutMs || !access.IsInWorld(patient))
		{
			return null;
		}

		var merged = access.GetCharacterData(patient) is { } current
			? ProstheticRemovalResult.Merge(current, operation.LimbIndex, result.Limbs) : null;
		if (merged is not null)
		{
			access.SaveCharacterData(patient, merged);
			if (ReferenceEquals(access.GetCharacterData(patient), merged))
			{
				return true;
			}
		}

		log.LogWarning("[MedicalOps3] patient {Patient} did not return a storable prosthesis removal for {OperationId} ({RowCount} rows).",
			patient, result.OperationId, result.Limbs.Count);
		return false;
	}
}
