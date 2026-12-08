using System;
using System.Linq;
using System.Runtime.CompilerServices;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.GameAdapter;

/// <summary>Applies a paid stock treatment without running a second inventory-spending delegate.
/// Only the patient's current native head receives the committed effect.</summary>
internal sealed class NativeFleshRebuilderResult(IWorldControl world, ISessionControl session, PlayerDeathCounter deaths)
{
	private static readonly ConditionalWeakTable<Body, AppliedTreatment> Applied = new();

	internal static ulong LastApplied(Body body) => Applied.TryGetValue(body, out var value) ? value.Id : 0;

	internal static void NoteApplied(Body body, ulong id) => Applied.GetOrCreateValue(body).Id = id;

	internal static void OnCheckpointRestored(GameAdapterDomains domains, GameCheckpoint checkpoint)
	{
		if (domains.Session.Role != SessionRole.Guest)
		{
			return;
		}

		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null; // Unity objects — ==
		var paid = checkpoint.Items.Where(row => row.Location.Kind == ItemLocationKind.Terminal
			&& row.Identity.DefinitionId == SpendFleshRebuilderLoadCommand.IngredientDefinition);
		var changed = false;
		foreach (var row in paid)
		{
			var itemId = row.Identity.InstanceId;
			domains.CharacterDataSync.RemoveCarriedItem(itemId);
			if (body != null) // Unity object — ==
			{
				changed |= PlayerInventoryPlacement.RemoveCarriedItemFromLocalBody(body, itemId);
			}

			domains.ItemApplication.RetireCommittedWorldCopy(itemId);
		}

		if (changed)
		{
			domains.CharacterDataSync.ReportInventoryChanged(body!);
		}
	}

	internal void Apply(GameAdapterDomains domains, Body? body, PlayerItemUseResultMsg msg)
	{
		var characters = domains.CharacterDataSync;
		var changed = false;
		if (ApplyToPatient(body, msg, characters.IsReplacingBody, (owner, itemId) =>
			{
				characters.RetireCarriedItem(owner, itemId);
				if (body != null) // Unity object — ==
				{
					changed |= PlayerInventoryPlacement.RemoveCarriedItemFromLocalBody(body, itemId);
				}
				domains.ItemApplication.RetireCommittedWorldCopy(itemId);
			}) || changed)
		{
			characters.ReportInventoryChanged(body!);
		}
	}

	private bool ApplyToPatient(Body? body, PlayerItemUseResultMsg msg, bool bodyReplacing, Action<ulong, ulong> retire)
	{
		if (msg.FleshRebuilder is not { } treatment || !session.SessionActive
			|| world.CurrentGeneration is not { } current || msg.FleshRebuilderGeneration is not { } generation
			|| current.RunEpoch != generation.RunEpoch)
		{
			return false;
		}

		// Item identities survive a layer change. The treatment gesture, in contrast, belongs to
		// the one layer and live body that admitted it.
		foreach (var paidId in msg.FleshRebuilderPaidItems)
		{
			retire(msg.UserSteamId, paidId);
		}

		if (msg.TargetSteamId != session.LocalSteamId || bodyReplacing || !session.LocalInWorld
			|| current.LayerIndex != generation.LayerIndex || deaths.Count != treatment.PatientDeaths
			|| !TryGetHead(body, msg.LimbIndex, out var head) || LastApplied(head.body) == treatment.TreatmentId
			|| FleshRebuilderTreatment.Select(head.body.bothEyesGone, head.body.disfigured, head.body.eyeGone) != treatment.Effect)
		{
			return false;
		}

		var patient = head.body;
		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			switch (treatment.Effect)
			{
				case FleshRebuilderEffect.RestoreFirstEye:
					patient.bothEyesGone = false;
					break;
				case FleshRebuilderEffect.RestoreFace:
					patient.disfigured = false;
					break;
				case FleshRebuilderEffect.RestoreSecondEye:
					patient.eyeGone = false;
					break;
				case FleshRebuilderEffect.RestoreTissue:
					head.muscleHealth = 100f;
					head.skinHealth = 100f;
					head.infected = true;
					head.infectionAmount = 50f;
					break;
			}
		}

		NoteApplied(patient, treatment.TreatmentId);
		patient.DoGoreSound();
		return true;
	}

	internal static bool TryGetHead(Body? body, int index, out Limb head)
	{
		if (body != null && body.alive && body.limbs is { } limbs && index >= 0 && index < limbs.Length
			&& limbs[index] is { isHead: true, dismembered: false } selected && selected != null && selected.body == body)
		{
			head = selected;
			return true;
		}

		head = null!;
		return false;
	}

	private sealed class AppliedTreatment
	{
		internal ulong Id { get; set; }
	}
}
