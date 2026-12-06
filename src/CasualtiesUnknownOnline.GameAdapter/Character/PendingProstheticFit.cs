using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using MapsterMapper;
using Microsoft.Extensions.Logging;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>A fit waiting on the host's exact payment decision, pinned to its original live body.</summary>
internal sealed class PendingProstheticFit(Body body, LimbStateEventMsg offer, IReadOnlyList<CharacterLimbMsg> before)
{
	private readonly string? _fittedDefinition = offer.Limbs.Count == 0 ? null : offer.Limbs[0].ProstheticItemId;
	internal LimbStateEventMsg Offer { get; } = offer;

	internal bool Matches(LimbStateEventMsg answer) => answer.FitAttempt == Offer.FitAttempt
		&& answer.FittedItemId == Offer.FittedItemId && answer.FittedAtLimb == Offer.FittedAtLimb
		&& SameLayer(Offer.FitGeneration, answer.FitGeneration);

	internal static bool SameLayer(WorldGenerationMsg? current, WorldGenerationMsg? reported) => current is not null && reported is not null
		&& current.RunEpoch == reported.RunEpoch && current.LayerIndex == reported.LayerIndex;

	internal void ApplyRefusal(Body? current, LimbStateEventMsg answer, IMapper mapper, ILogger log)
	{
		if (body == null || current != body || !body.alive) // Unity objects
		{
			return;
		}

		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		foreach (var old in before)
		{
			var limb = body.limbs[old.Index];
			if (limb.dismembered || !limb.prostheticInfo.hasProsthetic
				|| limb.prostheticInfo.itemId != _fittedDefinition)
			{
				continue;
			}

			mapper.Map(old, limb);
			NativeProstheticState.Apply(limb, old);
			limb.gameObject.SetActive(false);
		}

		if (answer is { FitDecision: 3, RefusedFitItem: { } payment } && payment.InstanceId == Offer.FittedItemId
			&& !ItemInstanceId.TryFindItem(payment.InstanceId, out _)
			&& ItemStateCodec.MaterializeItem(payment, body.transform.position) is { } item
			&& !LocalBodyPlacement.TryPlaceInSlot(body, payment, item, log, "ProstheticFit", out _))
		{
			ItemInstanceId.ZeroSubtree(item);
			Object.Destroy(item.gameObject);
			log.LogWarning("[ProstheticFit] returned payment {Item} has no accepting local slot; the authoritative item remains carried for re-entry.", payment.InstanceId);
		}
		PlayerCamera.main?.DoAlert("The host refused the prosthesis fitting.", false);
	}
}
