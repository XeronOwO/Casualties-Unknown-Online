using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using static CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.PlayerRemoteInventoryIntentService;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Commit the two item rows together and publish the matching inventory trees before replay.</summary>
internal sealed class RemoteItemPairSettlement(ISessionControl session, CharacterDataStore store, IItemControl items,
	ItemKernelAuthority kernel, IConsumeSemantics definitions)
{
	internal bool TryCommit(RemoteInventoryIntentMsg source, RemoteInventoryIntentMsg target, ItemState from, ItemState to,
		CharacterDataMsg sourceInventory, CharacterDataMsg targetInventory)
	{
		var consumed = source.Kind == RemoteInventoryIntentKind.LoadBattery;
		var liquid = RemoteLiquidTransferPlan.IsPour(source.Kind);
		ItemData remaining, filled;
		if (liquid)
		{
			var answer = new RemoteInventoryIntentMsg
			{
				Kind = source.Kind,
				Amount = source.Amount,
				SourceLiquids = source.SourceLiquids,
				TargetLiquids = target.TargetLiquids,
			};
			if (to.Identity.DefinitionId == "craftingbottle" || !answer.SourceLiquids.TrueForAll(s => definitions.IsKnownLiquid(s.LiquidId))
				|| !answer.TargetLiquids.TrueForAll(s => definitions.IsKnownLiquid(s.LiquidId))
				|| !RemoteLiquidTransferPlan.TryBuild(answer, definitions.LiquidCapacity(from.Identity.DefinitionId),
					definitions.LiquidCapacity(to.Identity.DefinitionId), from.Data, to.Data, out remaining, out filled))
			{
				return false;
			}
		}
		else if (!RemoteItemPairPlan.TryBuild(definitions, source.Kind, from.Identity.DefinitionId, to.Identity.DefinitionId,
			from.Data with { Condition = source.Condition, Favourited = consumed ? source.SourceFavourited : from.Data.Favourited },
			to.Data with { Condition = target.Condition }, out remaining, out filled))
		{
			return false;
		}

		var operation = new OperationId(source.PairQueryId);
		var actor = new ActorId(source.OwnerSteamId);
		var epoch = kernel.CurrentRunEpoch;
		const AuthorityKind authority = AuthorityKind.HostOnly;
		GameCommand debit = consumed
			? new DestroyItemCommand(operation, actor, epoch, authority, source.ItemInstanceId, TerminalKind.Consumed, from.Revision)
			{ RequiredCarriedItem = (actor, from.Identity.DefinitionId) }
			: new UpdateItemStateCommand(operation, actor, epoch, authority, source.ItemInstanceId, remaining, from.Revision);
		var credit = new UpdateItemStateCommand(operation, actor, epoch, authority, source.TargetItemInstanceId, filled, to.Revision);
		var pair = new CompositeGameCommand(operation, actor, epoch, authority, [debit, credit]);

		// Two children may share a single root. Clone that tree only once and retain its slot and customization.
		var first = PlayerCharacterAccess.CloneCharacter(sourceInventory);
		var second = source.TargetBodySteamId == 0 ? first : PlayerCharacterAccess.CloneCharacter(targetInventory);
		var roots = new HashSet<(ulong Holder, CharacterItemMsg Root)>();
		var receiver = source.TargetBodySteamId == 0 ? actor.Value : source.TargetBodySteamId;
		if (!Apply(first, actor.Value, from.Identity, remaining, source, roots)
			|| !Apply(second, receiver, to.Identity, filled, source, roots))
		{
			return false;
		}

		return kernel.TryExecuteHostCommand(pair, actor.Value, "remote-item-pair", out _, out _, () =>
		{
			store.StoreCommittedCharacter(actor.Value, first);
			if (source.TargetBodySteamId != 0)
			{
				store.StoreCommittedCharacter(source.TargetBodySteamId, second);
			}

			if (consumed && actor.Value != session.LocalSteamId)
			{
				items.RemoveTransferredItem(actor.Value, source.ItemInstanceId);
			}

			foreach (var (holder, root) in roots)
			{
				if (holder != session.LocalSteamId)
				{
					items.RegisterTransferredItem(holder, root.InstanceId, PlayerCharacterAccess.CloneItem(root));
					items.FireItemCarriedSyncReceived(session.LocalSteamId, holder, root, root.SlotIndex != -1);
				}
			}
		});
	}

	private static bool Apply(CharacterDataMsg snapshot, ulong holder, ItemIdentity identity, ItemData data,
		RemoteInventoryIntentMsg request, HashSet<(ulong Holder, CharacterItemMsg Root)> changed)
	{
		foreach (var root in snapshot.Items)
		{
			var item = root;
			if (root.InstanceId != identity.InstanceId && !TryFindItem(root.Contents, identity.InstanceId, out item))
			{
				continue;
			}

			if (request.Kind == RemoteInventoryIntentKind.LoadBattery && identity.InstanceId == request.ItemInstanceId)
			{
				if (item != root)
				{
					changed.Add((holder, root));
				}
				return CarriedItemUseTree.Remove(snapshot.Items, identity.InstanceId);
			}

			item.Condition = data.Condition;
			if (RemoteLiquidTransferPlan.IsPour(request.Kind))
			{
				item.Liquids = [.. data.Liquids.Select(s => new LiquidStackMsg { LiquidId = s.LiquidId, Amount = s.Amount })];
			}
			else if (request.Kind == RemoteInventoryIntentKind.LoadBattery)
			{
				item.Components.RemoveAll(c => c.TypeName == "BatteryItem");
				item.Components.Add(ItemKernelCodec.ToCharacterItem(identity, data).Components.Single(c => c.TypeName == "BatteryItem"));
			}
			changed.Add((holder, root));
			return true;
		}
		return false;
	}
}
