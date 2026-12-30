using System;
using Microsoft.Extensions.Logging;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Host-side state projection for the Stage 3 medical operations. It applies
/// the authoritative partial/final effects to the character/item snapshots and
/// builds the wire State/End payloads. It owns no session registry — that
/// lives in <see cref="OtherMedicalOperationSessionService"/>.
/// </summary>
internal sealed class OtherMedicalOperationApplier(
	PlayerCharacterAccess access,
	IItemControl items,
	ItemKernelAuthority kernelAuthority,
	ISessionControl session,
	ILogger log)
{

	private readonly PlayerCharacterAccess _access = access;
	private readonly PlayerItemUseCommit _commit = new(session, access, items, kernelAuthority, log);
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;
	private static readonly Random Rng = new();

	/// <summary>The CPR family's physiology, split out when stage 2 added the oxygen channel (the debt row's instruction).</summary>
	private readonly CprApplier _cpr = new(access);

	/// <summary>
	/// One chest compression (ticket `remote-medical-cpr.md`): the physiology lives in <see cref="CprApplier"/>, this
	/// commits the snapshot it returns and projects the state the operator's screen reads.
	/// </summary>
	internal bool ApplyCprCompression(OtherMedicalOperationSession session, float intervalSeconds, out MedicalOperationStateMsg? state)
	{
		state = null;
		if (!_cpr.TryCompress(session, intervalSeconds, out var newTarget, out _))
		{
			return false;
		}

		_access.SaveCharacterData(session.Target, newTarget!);
		state = BuildState(session, null, newTarget, null);
		return true;
	}

	/// <summary>One ventilation (stage 2's oxygen channel), the same split: the rule computes, this commits and projects.</summary>
	internal bool ApplyCprVentilation(OtherMedicalOperationSession session, float intervalSeconds, out MedicalOperationStateMsg? state)
	{
		state = null;
		if (!_cpr.TryVentilate(session, intervalSeconds, out var newTarget))
		{
			return false;
		}

		_access.SaveCharacterData(session.Target, newTarget!);
		state = BuildState(session, null, newTarget, null);
		return true;
	}

	internal bool ApplyBandageWrap(OtherMedicalOperationSession session, out MedicalOperationStateMsg? state)
	{
		state = null;
		if (!RemoteBandageMinigameCatalog.TryGet(session.ItemId, out var profile, out var turns)
			|| turns <= 0f)
		{
			return false;
		}

		var targetData = _access.GetCharacterData(session.Target);
		if (targetData is null || session.LimbIndex < 0 || session.LimbIndex >= targetData.Limbs.Count
			|| Supply(session) is not { } newItem)
		{
			return false;
		}
		var newTarget = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newTarget.Limbs[session.LimbIndex];
		if (limb.Dismembered)
		{
			return false;
		}

		// A roll can be partly used at admission. A late inventory report cannot refill it.
		var step = 1f / (18f * turns);
		var remaining = Math.Min(session.DressingLeft, newItem.Condition);
		if (remaining <= 0f || newItem.ItemId != session.ItemId)
		{
			return false;
		}

		// Accumulated float error must not leave a sliver for one extra turn.
		var destroyed = remaining <= step * 1.001f;
		var portion = destroyed ? remaining : step;
		newItem.Condition = destroyed ? 0f : remaining - portion;
		if (!_commit.CommitItemAfterUse(session.ItemOwner, newItem, destroyed))
		{
			return false;
		}

		session.DressingLeft = newItem.Condition;
		session.Progress = Math.Min(1f, session.Progress + portion);
		RemoteBandageMinigameCatalog.ApplyPortion(newTarget.Health!, limb, profile, portion);
		_access.SaveTreatment(session.ItemOwner, session.Target, newTarget);
		state = BuildState(session, null, newTarget, destroyed ? null : newItem);
		state.DressingId = session.ItemId;
		state.DressingFraction = portion;
		state.ItemDestroyed = destroyed;
		return true;
	}

	internal bool ApplyDislocationHit(OtherMedicalOperationSession session, bool wrench, out MedicalOperationStateMsg? state)
	{
		state = null;
		var targetData = _access.GetCharacterData(session.Target);
		if (targetData is null || session.LimbIndex < 0 || session.LimbIndex >= targetData.Limbs.Count)
		{
			return false;
		}

		var newTarget = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newTarget.Limbs[session.LimbIndex];
		if (!limb.Dislocated)
		{
			return false;
		}

		limb.Pain = Math.Max(0f, limb.Pain + (wrench ? RandomRange(4f, 10f) : RandomRange(15f, 24f)));
		_access.SaveCharacterData(session.Target, newTarget);

		state = BuildState(session, null, newTarget, null);
		return true;
	}

	internal bool CompleteDislocation(OtherMedicalOperationSession session, bool succeeded)
	{
		if (!succeeded)
		{
			return false;
		}

		var targetData = _access.GetCharacterData(session.Target);
		if (targetData is null || session.LimbIndex < 0 || session.LimbIndex >= targetData.Limbs.Count)
		{
			return false;
		}

		var newTarget = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newTarget.Limbs[session.LimbIndex];
		if (!limb.Dislocated)
		{
			return false;
		}

		limb.Dislocated = false;
		limb.DislocationTimer = 0f;
		_access.SaveCharacterData(session.Target, newTarget);
		return true;
	}

	internal bool ApplyAedStage(OtherMedicalOperationSession session, MedicalOperationUpdateAction action, float stageCode, out MedicalOperationStateMsg? state)
	{
		state = null;
		if (Supply(session) is not { } newItem)
		{
			return false;
		}

		if (action == MedicalOperationUpdateAction.Shock)
		{
			if (session.AedShockApplied)
			{
				return false;
			}

			// The device's own advice: a shock is only delivered to a fibrillating heart. When something else already
			// restarted the patient (CPR's perfusion crossing its threshold), the quiver is gone and this is the LOSER of
			// the shared trigger — refused before it burns skin or halves a pressure the body just rebuilt.
			var target = _access.GetCharacterData(session.Target);
			if (target?.Health is not { } shockHealth
				|| !AedShockPolicy.IsShockAdvised(shockHealth.FibrillationProgress, shockHealth.FibrillationForced))
			{
				return false;
			}

			newItem.Condition = Math.Max(0f, newItem.Condition - 0.14f);
			session.AedShockApplied = true;
		}
		else if (action == MedicalOperationUpdateAction.Stage && stageCode <= 0.5f)
		{
			if (session.AedStartDrained)
			{
				return false;
			}

			newItem.Condition = Math.Max(0f, newItem.Condition - 0.01f);
			session.AedStartDrained = true;
		}
		else if (action == MedicalOperationUpdateAction.Stage && stageCode > 0.5f)
		{
			if (session.AedAnalyzeDrained)
			{
				return false;
			}

			newItem.Condition = Math.Max(0f, newItem.Condition - 0.02f);
			session.AedAnalyzeDrained = true;
		}
		else
		{
			return false;
		}

		var destroyed = newItem.Condition <= 0f;
		if (!_commit.CommitItemAfterUse(session.ItemOwner, newItem, destroyed))
		{
			return false;
		}

		if (action == MedicalOperationUpdateAction.Shock)
		{
			ApplyDefibrillation(session, chance: 1f);
		}

		var targetData = _access.GetCharacterData(session.Target);
		state = BuildState(session, null, targetData, destroyed ? null : newItem);
		state.ItemDestroyed = destroyed;
		return true;
	}

	internal bool ApplyManualShock(OtherMedicalOperationSession session, float charge, out MedicalOperationStateMsg? state)
	{
		state = null;
		if (Supply(session) is not { } newItem)
		{
			return false;
		}
		newItem.Condition = Math.Max(0f, newItem.Condition - charge / 4000f);
		var destroyed = newItem.Condition <= 0f;
		if (!_commit.CommitItemAfterUse(session.ItemOwner, newItem, destroyed))
		{
			return false;
		}

		var targetData = _access.GetCharacterData(session.Target);
		var fibrillation = targetData?.Health?.FibrillationProgress ?? 0f;
		var chance = Math.Max(0f, Math.Min(1f, 1f - Math.Abs(fibrillation - charge * 0.5f) / 40f));
		ApplyDefibrillation(session, chance);

		state = BuildState(session, null, _access.GetCharacterData(session.Target), destroyed ? null : newItem);
		state.ItemDestroyed = destroyed;
		return true;
	}

	internal void DrainManualDefibTime(OtherMedicalOperationSession session, long nowMs)
	{
		var elapsedSeconds = Math.Max(0f, (nowMs - session.StartedMs) / 1000f - session.ManualDefibSeconds);
		if (elapsedSeconds <= 0f)
		{
			return;
		}

		if (Supply(session) is not { } newItem)
		{
			return;
		}
		newItem.Condition = Math.Max(0f, newItem.Condition - elapsedSeconds / 800f);
		var destroyed = newItem.Condition <= 0f;
		if (!_commit.CommitItemAfterUse(session.ItemOwner, newItem, destroyed))
		{
			return;
		}
		session.ManualDefibSeconds += elapsedSeconds;
	}

	internal MedicalOperationEndCommittedMsg BuildTerminal(OtherMedicalOperationSession session, MedicalOperationTerminalReason reason)
	{
		var targetData = _access.GetCharacterData(session.Target);
		var itemAfter = session.Kind == MedicalOperationKind.ProstheticRepair
			? (ProstheticRepairOperationApplier.FindHeldMaterial(_kernelAuthority, session.ItemOwner, session.ItemInstanceId) is { } material
				? ItemKernelAuthority.ToCharacterItem(material) : null)
			: Supply(session);
		var awarded = session.Kind is MedicalOperationKind.SplintRemoval or MedicalOperationKind.TourniquetRemoval
			? FindAwardedItem(_access.GetCharacterData(session.Operator), session)
			: null;

		return new MedicalOperationEndCommittedMsg
		{
			OperationId = session.OperationId,
			OperatorSteamId = session.Operator,
			ItemOwnerSteamId = session.ItemOwner,
			TargetSteamId = session.Target,
			ItemInstanceId = session.ItemInstanceId,
			LimbIndex = session.LimbIndex,
			TerminalReason = reason,
			Kind = session.Kind,
			ActionProgress = session.Progress,
			ItemAfter = itemAfter,
			AwardedItem = awarded,
			ImmediateProstheticRemoval = session.ProstheticCheckId != 0,
			TargetHealth = targetData?.Health,
			TargetLimbs = targetData?.Limbs is null ? [] : [.. targetData.Limbs],
		};
	}

	internal static MedicalOperationStateMsg BuildState(
		OtherMedicalOperationSession session,
		CharacterDataMsg? operatorData,
		CharacterDataMsg? targetData,
		CharacterItemMsg? itemAfter)
	{
		return new MedicalOperationStateMsg
		{
			OperationId = session.OperationId,
			OperatorSteamId = session.Operator,
			ItemOwnerSteamId = session.ItemOwner,
			TargetSteamId = session.Target,
			ItemInstanceId = session.ItemInstanceId,
			LimbIndex = session.LimbIndex,
			Kind = session.Kind,
			ActionProgress = session.Progress,
			Sequence = session.Sequence + 1,
			ItemAfter = itemAfter,
			TargetHealth = targetData?.Health,
			TargetLimbs = targetData?.Limbs is null ? [] : [.. targetData.Limbs],
		};
	}

	private void ApplyDefibrillation(OtherMedicalOperationSession session, float chance)
	{
		var targetData = _access.GetCharacterData(session.Target);
		if (targetData is null || session.LimbIndex < 0 || session.LimbIndex >= targetData.Limbs.Count)
		{
			return;
		}

		var newTarget = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newTarget.Limbs[session.LimbIndex];
		limb.SkinHealth = Math.Max(0f, limb.SkinHealth - 5f);
		limb.Pain = Math.Max(0f, limb.Pain + 20f);

		if (newTarget.Health is { } health && limb.Index == 1 && health.Alive)
		{
			if (chance >= 1f || Rng.NextDouble() < chance)
			{
				health.FibrillationProgress = 0f;
				health.BloodPressure = Math.Max(0f, health.BloodPressure * 0.5f);
			}
		}

		_access.SaveCharacterData(session.Target, newTarget);
	}

	private CharacterItemMsg? Supply(OtherMedicalOperationSession operation)
	{
		if (operation.ItemInstanceId == 0 || _access.GetCharacterData(operation.ItemOwner) is not { } inventory
			|| !_commit.TryResolveCarried(operation.ItemOwner, inventory, operation.ItemInstanceId, out var item)
			|| item.ItemId != operation.ItemId)
		{
			return null;
		}

		return PlayerCharacterAccess.CloneItem(item);
	}
	private CharacterItemMsg? FindAwardedItem(CharacterDataMsg? operatorData, OtherMedicalOperationSession session)
	{
		if (operatorData is null || session.AwardedItemId == 0)
		{
			return null;
		}

		var index = FindItemIndex(operatorData, session.AwardedItemId);
		return index < 0 || index >= operatorData.Items.Count ? null : PlayerCharacterAccess.CloneItem(operatorData.Items[index]);
	}

	private static int FindItemIndex(CharacterDataMsg data, ulong itemInstanceId)
	{
		for (var i = 0; i < data.Items.Count; i++)
		{
			if (data.Items[i].InstanceId == itemInstanceId)
			{
				return i;
			}
		}

		return -1;
	}

	private static float RandomRange(float min, float max) => (float)(Rng.NextDouble() * (max - min) + min);
}
