using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Captures the exact load offered to the patient and commits its price with the scoped
/// patient update. It holds no pending offers; the interaction lifecycle must own them.</summary>
internal sealed class FleshRebuilderSettlement(ItemKernelAuthority authority, CharacterDataStore characters, ISessionControl session)
{
	internal FleshRebuilderOffer? Capture(ulong operatorId, ulong patient, ulong toolId, int headIndex)
	{
		if (session.Role != SessionRole.Host || operatorId == 0 || patient == 0 || operatorId == patient || headIndex < 0
			|| Snapshot(patient) is not { Health: { Alive: true } } body
			|| new KernelWorldGenerationSource(authority).Current is not { } generation
			|| WorldReportGeneration.Relate(generation, body.Generation) != WorldGenerationRelation.Current
			|| body.Limbs.Find(row => row.Index == headIndex) is not { IsHead: true, Dismembered: false }
			|| authority.FindItem(toolId) is not { Data.Condition: > 0f } tool
			|| tool.Identity.DefinitionId != SpendFleshRebuilderLoadCommand.ToolDefinition
			|| ItemLocationChain.HolderOf(tool, authority.FindItem) != operatorId)
		{
			return null;
		}

		var contents = authority.QueryItems().Values
			.Where(row => row.Location.Kind == ItemLocationKind.Contained && row.Location.ParentItemId == toolId).ToArray();
		if (contents.Length < SpendFleshRebuilderLoadCommand.MinimumIngredients
			|| contents.Any(row => row.Identity.DefinitionId != SpendFleshRebuilderLoadCommand.IngredientDefinition || !(row.Data.Condition > 0f)))
		{
			return null;
		}

		var load = Array.AsReadOnly(contents.Select(row => new ExpectedRevision(row.Identity.InstanceId, row.Revision)).ToArray());
		return new FleshRebuilderOffer(operatorId, patient, headIndex, body.Deaths, generation, new(toolId, tool.Revision), load);
	}

	internal bool TryCommit(FleshRebuilderOffer offer, FleshRebuilderEffect effect)
	{
		if (session.Role != SessionRole.Host || !session.SessionActive || !session.LocalInWorld
			|| !InWorld(offer.Operator) || !InWorld(offer.Patient)
			|| new KernelWorldGenerationSource(authority).Current != offer.Generation
			|| Snapshot(offer.Operator) is not { Health: { Alive: true } } operatorData
			|| Snapshot(offer.Patient) is not { } patient
			|| WorldReportGeneration.Relate(offer.Generation, patient.Generation) != WorldGenerationRelation.Current
			|| patient.Deaths != offer.PatientDeaths
			|| characters.RebuilderReports.IsPending(offer.Patient, offer.Generation, offer.PatientDeaths)
			|| authority.QueryPlayers()?.Players.FirstOrDefault(row => row.SteamId == offer.Patient) is not { Alive: true, Body: { } body } player
			|| player.LimbFacts.FirstOrDefault(row => row.Index == offer.HeadIndex) is not { IsHead: true, Dismembered: false }
			|| effect != FleshRebuilderTreatment.Select(body.BothEyesGone, body.Disfigured, body.EyeGone)
			|| FleshRebuilderTreatment.Merge(patient, offer.HeadIndex, effect) is not { } treated
			|| CharacterDataFinite.FirstNonFinite(treated) is not null)
		{
			return false;
		}

		body = effect switch
		{
			FleshRebuilderEffect.RestoreFirstEye => body with { BothEyesGone = false },
			FleshRebuilderEffect.RestoreFace => body with { Disfigured = false },
			FleshRebuilderEffect.RestoreSecondEye => body with { EyeGone = false },
			_ => body,
		};
		var updated = player.WithBody(body);
		if (effect == FleshRebuilderEffect.RestoreTissue)
		{
			updated = updated.WithLimbs([.. player.LimbFacts.Select(row => row.Index == offer.HeadIndex ? row with { Infected = true } : row)]);
		}

		var actor = new ActorId(offer.Operator);
		var epoch = authority.CurrentRunEpoch;
		const AuthorityKind kind = AuthorityKind.HostOnly;
		var spend = new SpendFleshRebuilderLoadCommand(authority.NextOperationId(), actor, epoch, offer.Tool, offer.Load);
		var operation = authority.NextOperationId();
		var use = new CommittedFleshRebuilderUse(operation.Value, offer.Generation.LayerIndex, offer.PatientDeaths, effect, offer.HeadIndex, epoch.Value);
		var status = new UpdatePlayerStatusCommand(authority.NextOperationId(), actor, epoch, kind, updated with { LastRebuilderTreatment = use });
		var result = new RecordPlayerItemUseResultCommand(operation, actor, epoch, kind, offer.Operator, offer.Patient,
			offer.Tool.AggregateId, false, null, null, null, [], [], offer.HeadIndex, [], FleshRebuilder: use);
		var commit = new CompositeGameCommand(operation, actor, epoch, kind, [spend, status, result]);
		var paid = CharacterDataClone.Of(operatorData);
		foreach (var ingredient in offer.Load)
		{
			CarriedItemUseTree.Remove(paid.Items, ingredient.AggregateId);
		}

		return authority.TryExecuteHostCommand(commit, actor.Value, "flesh-rebuilder", out _, out _, () =>
		{
			characters.StoreCommittedCharacter(offer.Operator, paid);
			characters.StoreCommittedCharacter(offer.Patient, treated);
			if (offer.Patient != session.LocalSteamId)
			{
				treated.Health!.AppliedRebuilderTreatment = use.TreatmentId;
				characters.RebuilderReports.Record(offer.Patient, epoch.Value, offer.HeadIndex, use);
			}
		});
	}

	/// <summary>Reports may predate the receipt. The kernel's terminal stock does not return to the carried tree.</summary>
	internal static void RemoveTerminalIngredients(IList<CharacterItemMsg> items, ItemKernelAuthority authority)
	{
		for (var i = items.Count - 1; i >= 0; i--)
		{
			var item = items[i];
			if (item.ItemId == SpendFleshRebuilderLoadCommand.IngredientDefinition
				&& authority.FindItem(item.InstanceId) is { Identity.DefinitionId: SpendFleshRebuilderLoadCommand.IngredientDefinition, Location.Kind: ItemLocationKind.Terminal })
			{
				items.RemoveAt(i);
			}
			else if (item.Contents.Count > 0)
			{
				RemoveTerminalIngredients(item.Contents, authority);
			}
		}
	}

	private bool InWorld(ulong owner) => owner == session.LocalSteamId
		? session.LocalInWorld
		: session.TryGetMember(owner, out var member) && member.Handshaken && member.InWorld;

	private CharacterDataMsg? Snapshot(ulong owner) => owner == session.LocalSteamId
		? characters.GetHostCharacterData()
		: characters.GetSavedCharacter(owner);
}
