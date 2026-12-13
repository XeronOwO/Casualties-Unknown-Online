using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Paid world transitions retire the exact item even if the payer moved it while awaiting a reply.</summary>
internal sealed class MechanismPaymentProjection(EntityEventKind kind, string material, ISessionControl session,
	CloneFactTable clones, ItemApplication items)
{
	internal TrapStateChangedEvent? Apply(CommittedBatch batch)
	{
		TrapStateChangedEvent? transition = null;
		ItemDestroyedEvent? payment = null;
		foreach (var fact in batch.Events)
		{
			if (fact is TrapStateChangedEvent change && change.Kind == (int)kind)
			{
				transition = change;
			}
			else if (fact is ItemDestroyedEvent { Kind: TerminalKind.Consumed } consumed && consumed.Identity.DefinitionId == material)
			{
				payment = consumed;
			}
		}

		if (transition is null || payment is null)
		{
			return null;
		}

		var paidId = payment.Identity.InstanceId;
		clones.RetireCarriedItem(batch.Actor.Value, paidId);
		RetirePayment(paidId);
		return transition;
	}

	internal void OnCheckpointRestored(GameCheckpoint checkpoint)
	{
		if (session.Role != SessionRole.Guest)
		{
			return;
		}

		// A following guest may keep its body while the new scene is still loading.
		foreach (var row in checkpoint.Items)
		{
			if (row.Identity.DefinitionId == material && row.Location.Kind == ItemLocationKind.Terminal)
			{
				clones.RemoveCarriedItem(row.Identity.InstanceId);
				RetirePayment(row.Identity.InstanceId);
			}
		}
	}

	private void RetirePayment(ulong paidId)
	{
		var camera = PlayerCamera.main;
		if (camera != null && camera.body != null) // Unity objects can outlive the native instance.
		{
			PlayerInventoryPlacement.RemoveCarriedItemFromLocalBody(camera.body, paidId);
		}

		items.RetireCommittedWorldCopy(paidId);
	}
}
