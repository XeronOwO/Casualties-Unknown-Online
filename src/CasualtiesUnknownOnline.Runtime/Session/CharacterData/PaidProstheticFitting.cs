using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>The owner reports the real fit before ordinary limb events. Commit its exact carried
/// payment before publishing the bounded authoritative body state.</summary>
internal sealed class PaidProstheticFitting
{
	private readonly Dictionary<ulong, LimbStateEventMsg> _lastAnswer = [];

	internal void Clear() => _lastAnswer.Clear();

	internal LimbStateEventMsg? Resolve(ISessionControl session, ItemKernelAuthority authority,
		CharacterSnapshotArchive archive, LimbStateEventMsg offer, out bool committed)
	{
		committed = false;
		if (session.Role != SessionRole.Host || offer.FitAttempt == 0 || offer.FittedItemId == 0 || offer.FitGeneration is null
			|| offer.FitDecision != 0 || offer.RefusedFitItem is not null
			|| !session.TryGetMember(offer.OwnerSteamId, out var member) || !member.Handshaken || !member.InWorld)
		{
			return null;
		}

		if (_lastAnswer.TryGetValue(offer.OwnerSteamId, out var response) && response.FitAttempt == offer.FitAttempt
			&& response.FittedItemId == offer.FittedItemId && response.FittedAtLimb == offer.FittedAtLimb
			&& response.FitGeneration is { } previous && previous.RunEpoch == offer.FitGeneration.RunEpoch
			&& previous.LayerIndex == offer.FitGeneration.LayerIndex)
		{
			return response;
		}

		var current = archive.FindOrClaim(offer.OwnerSteamId);
		var correlation = new LimbStateEventMsg
		{
			OwnerSteamId = offer.OwnerSteamId,
			FittedItemId = offer.FittedItemId,
			FittedAtLimb = offer.FittedAtLimb,
			FitAttempt = offer.FitAttempt,
			FitGeneration = offer.FitGeneration
		};
		committed = TryCommit(authority, current, offer, fitted => archive.Store(offer.OwnerSteamId, fitted));
		return RecordAnswer(authority, current, correlation, committed);
	}

	private LimbStateEventMsg RecordAnswer(ItemKernelAuthority authority, CharacterDataMsg? current, LimbStateEventMsg offer, bool committed)
	{
		var answer = new LimbStateEventMsg
		{
			OwnerSteamId = offer.OwnerSteamId,
			FitAttempt = offer.FitAttempt,
			FittedAtLimb = offer.FittedAtLimb,
			FittedItemId = offer.FittedItemId,
			FitGeneration = offer.FitGeneration,
			FitDecision = committed ? 1 : 2,
		};
		if (!committed && authority.FindItem(offer.FittedItemId) is { } item
			&& ItemLocationChain.HolderOf(item, authority.FindItem) == offer.OwnerSteamId)
		{
			var carried = ItemKernelAuthority.ToCharacterItem(item);
			if (current is not null && CarriedItemUseTree.TryFind(current.Items, offer.FittedItemId, out var saved))
			{
				carried.SlotIndex = saved.SlotIndex;
			}
			answer.FitDecision = 3;
			answer.RefusedFitItem = carried;
		}

		_lastAnswer[offer.OwnerSteamId] = answer;
		return answer;
	}

	// A periodic snapshot is not a payment, even if a locally successful native fit arrived there first.
	internal static void PreserveUnpaidAttachment(CharacterDataMsg previous, CharacterDataMsg report)
	{
		if (previous.Health is not { Alive: true } || report.Health is not { Alive: true }
			|| previous.Deaths != report.Deaths || previous.Generation is not { } before || report.Generation is not { } now
			|| before.RunEpoch != now.RunEpoch || before.LayerIndex != now.LayerIndex)
		{
			return;
		}

		for (var i = 0; i < report.Limbs.Count; i++)
		{
			var row = report.Limbs[i];
			if (!row.Dismembered && row.HasProsthetic && row.ProstheticItemId is "peglimb" or "steelprosthesis" or "peo"
				&& previous.Limbs.Find(candidate => candidate.Index == row.Index) is { Dismembered: true } stored)
			{
				report.Limbs[i] = CharacterDataClone.Limb(stored);
			}
		}
	}

	internal static bool TryCommit(ItemKernelAuthority authority, CharacterDataMsg? current,
		LimbStateEventMsg msg, Action<CharacterDataMsg> record)
	{
		if (current is null || msg.OwnerSteamId == 0 || msg.FittedItemId == 0 || msg.Health is not null
			|| WorldReportGeneration.Relate(new KernelWorldGenerationSource(authority).Current, msg.FitGeneration) != WorldGenerationRelation.Current
			|| authority.QueryPlayers()?.Players.FirstOrDefault(row => row.SteamId == msg.OwnerSteamId) is not { Alive: true } player
			|| authority.FindItem(msg.FittedItemId) is not { } payment || payment.Location.Kind == ItemLocationKind.Terminal
			|| ProstheticFittingResult.Merge(current, msg.FittedAtLimb, payment.Identity.DefinitionId, msg.Limbs) is not { } fitted
			|| CharacterDataFinite.FirstNonFinite(fitted) is not null)
		{
			return false;
		}

		var actor = new ActorId(msg.OwnerSteamId);
		var consume = new DestroyItemCommand(authority.NextOperationId(), actor, authority.CurrentRunEpoch, AuthorityKind.HostOnly,
			msg.FittedItemId, TerminalKind.Consumed, payment.Revision)
		{ RequiredCarriedItem = (actor, payment.Identity.DefinitionId) };
		CarriedItemUseTree.Remove(fitted.Items, msg.FittedItemId);
		var status = new UpdatePlayerStatusCommand(authority.NextOperationId(), actor, authority.CurrentRunEpoch, AuthorityKind.HostOnly,
			player.WithLimbs([.. fitted.Limbs.Select(PlayerKernelLimbProjection.ToPlayerLimbState)]));
		var commit = new CompositeGameCommand(authority.NextOperationId(), actor, authority.CurrentRunEpoch, AuthorityKind.HostOnly, [consume, status]);
		if (!authority.TryExecuteHostCommand(commit, actor.Value, "prosthetic-fit", out _, out _, () => record(fitted)))
		{
			return false;
		}

		msg.FittedItemId = 0;
		msg.FittedAtLimb = 0;
		msg.FitGeneration = null;
		msg.FitAttempt = 0;
		msg.Limbs = fitted.Limbs;
		msg.Health = fitted.Health;
		return true;
	}
}
