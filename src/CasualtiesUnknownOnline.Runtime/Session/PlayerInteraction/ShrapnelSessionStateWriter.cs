using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Pure state projection for the shared shrapnel session: initial piece
/// layout, authoritative limb/item side effects and the wire State/End
/// payloads. It owns no mutable session state; the
/// <see cref="ShrapnelOperationSessionService"/> keeps the registry and
/// arbitration lifecycle.
/// </summary>
internal sealed class ShrapnelSessionStateWriter(
	PlayerCharacterAccess access,
	IItemControl items,
	ItemKernelAuthority kernelAuthority,
	ISessionControl session,
	ILogger log)
{
	private const int MaxPieces = 5;
	private const float RemoveThresholdY = 35f;
	private const float TweezersConditionCost = 0.01f;
	private static readonly float[] DefaultX = [-248f, -143f, 0f, 116f, 208f];
	private const float DefaultY = -316.85f;

	private readonly PlayerCharacterAccess _access = access;
	private readonly PlayerItemUseCommit _commit = new(session, access, items, kernelAuthority, log);
	private readonly ILogger _log = log;

	internal void InitializePieces(ShrapnelOperationSession shrapnel, int activeCount)
	{
		for (var i = 0; i < MaxPieces; i++)
		{
			shrapnel.Pieces[i] = new ShrapnelPieceState
			{
				PieceIndex = i,
				X = DefaultX[i],
				Y = DefaultY,
				Removed = i >= activeCount,
			};
		}
	}

	internal bool DrainTweezers(ulong holder, ulong itemInstanceId)
	{
		if (_access.GetCharacterData(holder) is not { } data
			|| !_commit.TryResolveCarried(holder, data, itemInstanceId, out var item)
			|| !ShrapnelStartValidator.IsTweezers(item.ItemId) || !(item.Condition > 0f))
		{
			return false;
		}

		var spent = PlayerCharacterAccess.CloneItem(item);
		spent.Condition = Math.Max(0f, spent.Condition - TweezersConditionCost);
		return _commit.CommitItemAfterUse(holder, spent, false);
	}

	/// <summary>
	/// Whether the session's treated limb is the target's head. It is the one fact the derived draw
	/// needs from the authoritative body, because the native <c>BreakGrasp</c> draws the brain roll
	/// only for a head limb.
	/// </summary>
	internal bool IsHeadLimb(ShrapnelOperationSession shrapnel)
	{
		var targetData = _access.GetCharacterData(shrapnel.Target);
		return targetData is not null
			&& shrapnel.LimbIndex >= 0
			&& shrapnel.LimbIndex < targetData.Limbs.Count
			&& targetData.Limbs[shrapnel.LimbIndex].IsHead;
	}

	/// <summary>
	/// Writes one grip slip's values onto the authoritative limb. The values arrive already drawn (see
	/// <see cref="ShrapnelGripSlipRoller"/>): this type owns the write, not the roll, so the authority's
	/// numbers and the operator's screen come from ONE derivation instead of two.
	/// <para>
	/// The arithmetic mirrors the native <c>ShrapnelMinigame.BreakGrasp</c> read for read, including
	/// its absence of clamping. A clamp here would commit a different number than the one both sides
	/// drew whenever a limb field sits below the draw — which is exactly the divergence the derived
	/// window exists to remove — and the native path itself writes those fields negative.
	/// </para>
	/// </summary>
	internal void ApplyBreakGrasp(ShrapnelOperationSession shrapnel, ShrapnelGripSlipValues values)
	{
		var targetData = _access.GetCharacterData(shrapnel.Target);
		if (targetData is null || shrapnel.LimbIndex < 0 || shrapnel.LimbIndex >= targetData.Limbs.Count)
		{
			return;
		}

		var newData = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newData.Limbs[shrapnel.LimbIndex];
		limb.SkinHealth -= values.Skin;
		limb.BleedAmount += values.Bleed;
		limb.Pain += values.Pain;
		if (values.BrainLoss > 0f && limb.IsHead && newData.Health is not null)
		{
			newData.Health.BrainHealth -= values.BrainLoss;
		}

		_access.SaveCharacterData(shrapnel.Target, newData);
		_log.LogInformation("[Shrapnel] session {OperationId} break-grasp applied to {Target} limb {Limb}: skin -{Skin} bleed +{Bleed} pain +{Pain} brain -{Brain}.",
			shrapnel.OperationId, shrapnel.Target, shrapnel.LimbIndex, values.Skin, values.Bleed, values.Pain, values.BrainLoss);
	}

	internal void UpdateAuthoritativeLimb(ShrapnelOperationSession shrapnel)
	{
		var targetData = _access.GetCharacterData(shrapnel.Target);
		if (targetData is null || shrapnel.LimbIndex < 0 || shrapnel.LimbIndex >= targetData.Limbs.Count)
		{
			return;
		}

		var newData = PlayerCharacterAccess.CloneCharacter(targetData);
		var limb = newData.Limbs[shrapnel.LimbIndex];
		limb.Shrapnel = shrapnel.Pieces.Values.Count(p => !p.Removed);
		_access.SaveCharacterData(shrapnel.Target, newData);
	}

	internal MedicalOperationStateMsg BuildState(ShrapnelOperationSession shrapnel, ulong recipient, bool patientChanged, ulong joined)
	{
		// A grasp or pointer move changes the shared pieces only. Sending an earlier body here
		// would overwrite a concurrent injury and trigger an immediate report from the patient.
		var targetData = patientChanged ? _access.GetCharacterData(shrapnel.Target) : null;
		var operatorId = shrapnel.Operators.Contains(recipient) ? recipient : shrapnel.Operators.FirstOrDefault();
		var holder = shrapnel.ItemOwners.TryGetValue(joined, out var owner) ? owner : 0;
		ulong itemInstanceId = 0;
		CharacterItemMsg? itemAfter = null;
		if (holder == recipient && shrapnel.OperatorItems.TryGetValue(joined, out var itemId))
		{
			operatorId = joined;
			itemInstanceId = itemId;
			itemAfter = FindItemAfter(holder, itemId);
		}

		return new MedicalOperationStateMsg
		{
			OperationId = shrapnel.OperationId,
			OperatorSteamId = operatorId,
			ItemOwnerSteamId = holder,
			TargetSteamId = shrapnel.Target,
			ItemInstanceId = itemInstanceId,
			LimbIndex = shrapnel.LimbIndex,
			// Named, and not left to the default: the receiving client routes on the kind, and a state
			// that does not name Shrapnel takes the injection branch — which a shrapnel state cannot
			// satisfy (it carries no AppliedDose), so the write below would be dropped in silence while
			// the target's next 1 Hz report carried its un-damaged limb straight back over the
			// authority's own copy. Every message of this session names it, the terminal included.
			Kind = MedicalOperationKind.Shrapnel,
			Sequence = shrapnel.Sequence,
			ShrapnelPieces = BuildPieces(shrapnel),
			ItemAfter = itemAfter,
			TargetHealth = targetData?.Health,
			TargetLimbs = targetData?.Limbs is null ? [] : [.. targetData.Limbs],
		};
	}

	internal MedicalOperationEndCommittedMsg BuildTerminal(ShrapnelOperationSession shrapnel, MedicalOperationTerminalReason reason)
	{
		var targetData = reason == MedicalOperationTerminalReason.Completed ? _access.GetCharacterData(shrapnel.Target) : null;
		return new MedicalOperationEndCommittedMsg
		{
			OperationId = shrapnel.OperationId,
			OperatorSteamId = shrapnel.Operators.FirstOrDefault(),
			TargetSteamId = shrapnel.Target,
			LimbIndex = shrapnel.LimbIndex,
			Kind = MedicalOperationKind.Shrapnel,
			TerminalReason = reason,
			ShrapnelPieces = BuildPieces(shrapnel),
			TargetHealth = targetData?.Health,
			TargetLimbs = targetData?.Limbs is null ? [] : [.. targetData.Limbs],
		};
	}

	internal static List<ShrapnelPieceMsg> BuildPieces(ShrapnelOperationSession shrapnel) =>
	[.. shrapnel.Pieces.Values.OrderBy(p => p.PieceIndex).Select(p => new ShrapnelPieceMsg
	{
		PieceIndex = p.PieceIndex,
		X = p.X,
		Y = p.Y,
		OwnerSteamId = p.Owner,
		Removed = p.Removed,
	})];

	private CharacterItemMsg? FindItemAfter(ulong steamId, ulong itemInstanceId)
	{
		var data = _access.GetCharacterData(steamId);
		if (data is null)
		{
			return null;
		}

		return CarriedItemUseTree.TryFind(data.Items, itemInstanceId, out var item)
			? PlayerCharacterAccess.CloneItem(item) : null;
	}

}
