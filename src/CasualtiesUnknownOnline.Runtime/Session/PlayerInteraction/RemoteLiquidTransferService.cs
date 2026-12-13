using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;
using static CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.PlayerRemoteInventoryIntentService;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>The owner answers without pouring. Only a committed pair can trigger a native pour and its weight check.</summary>
internal sealed class RemoteLiquidTransferService(ISessionControl session, PlayerCharacterAccess characters, CharacterDataStore store,
	IHostRules rules, IItemControl items, ItemKernelAuthority kernel, IConsumeSemantics definitions,
	ITimeSource time, ILogger log) : IDisposable
{
	private readonly Dictionary<ulong, Question> _pending = [];
	private readonly Dictionary<ulong, Question> _local = [];
	private Action<RemoteInventoryIntentMsg>? _committed;
	private Action<RemoteInventoryIntentMsg, ulong, string>? _refuse;

	private sealed record Question(ulong Requester, ulong Owner, ulong Source, ulong Receiver, RemoteInventoryIntentKind Kind,
		float Amount, ulong FromRevision, ulong ToRevision, RunEpoch Epoch, int? Layer, long Deadline)
	{
		internal bool Matches(RemoteInventoryIntentMsg msg) => msg.OwnerSteamId == Owner && msg.ItemInstanceId == Source
			&& msg.TargetItemInstanceId == Receiver && msg.Kind == Kind && msg.Amount == Amount
			&& msg.TargetBodySteamId == 0 && msg.TargetContainerInstanceId == 0 && msg.SlotSelection == 0
			&& msg.LimbSelection == 0 && msg.TargetTraderPosition is null;

		internal RemoteInventoryIntentMsg? Answer { get; set; }
	}

	internal void Bind(Action<RemoteInventoryIntentMsg> committed, Action<RemoteInventoryIntentMsg, ulong, string> refuse)
	{
		_committed = committed;
		_refuse = refuse;
		kernel.BatchCommitted += OnCommitted;
		kernel.BatchApplied += OnCommitted;
	}

	public void Dispose()
	{
		kernel.BatchCommitted -= OnCommitted;
		kernel.BatchApplied -= OnCommitted;
		_committed = null;
		_refuse = null;
		Reset();
	}

	internal void Reset()
	{
		_pending.Clear();
		_local.Clear();
	}

	internal void Tick()
	{
		Expire(_pending);
		Expire(_local);
	}

	private void Expire(Dictionary<ulong, Question> questions)
	{
		if (questions.Count == 0)
		{
			return;
		}

		var now = time.NowMs;
		foreach (var id in questions.Where(p => p.Value.Deadline <= now).Select(p => p.Key).ToArray())
		{
			if (questions.Remove(id, out var expired) && expired.Requester != 0)
			{
				_refuse?.Invoke(new RemoteInventoryIntentMsg { Kind = expired.Kind, ItemInstanceId = expired.Source },
					expired.Requester, "the owner's liquid transfer confirmation timed out.");
			}
		}
	}

	private ItemState? Container(ulong owner, ulong id)
	{
		if (kernel.FindItem(id) is not { } state || definitions.LiquidCapacity(state.Identity.DefinitionId) <= 0f)
		{
			return null;
		}

		// A transfer of the whole bag moves the root, not the child rows.
		return ItemLocationChain.HolderOf(state, kernel.FindItem) == owner ? state : null;
	}

	internal bool IsLiquidPair(CharacterItemMsg source, CharacterItemMsg target) =>
		definitions.LiquidCapacity(source.ItemId) > 0f && definitions.LiquidCapacity(target.ItemId) > 0f;

	internal bool CanAsk(RemoteInventoryIntentMsg msg, CharacterDataMsg snapshot, CharacterItemMsg original)
	{
		Expire(_pending);
		var source = msg.ItemInstanceId;
		var target = msg.TargetItemInstanceId;
		return TryFindItem(snapshot.Items, target, out var receiver) && receiver.ItemId != "craftingbottle"
			&& IsLiquidPair(original, receiver) && MayAskOwner(msg.OwnerSteamId, original) && MayAskOwner(msg.OwnerSteamId, receiver)
			&& !_pending.Values.Any(p => p.Source == source || p.Source == target || p.Receiver == source || p.Receiver == target);
	}

	// An owner may register a new item before answering. Never adopt an item from a viewer's request.
	private bool MayAskOwner(ulong owner, CharacterItemMsg item) => kernel.FindItem(item.InstanceId) is null
		|| Container(owner, item.InstanceId)?.Identity.DefinitionId == item.ItemId;

	internal RemoteInventoryIntentMsg Ask(ulong requester, RemoteInventoryIntentMsg msg)
	{
		var id = kernel.NextOperationId().Value;
		_pending[id] = Capture(requester, msg, RemoteIntentArbitration.LeaseMs);
		return new RemoteInventoryIntentMsg
		{
			Kind = msg.Kind,
			Amount = msg.Amount,
			ItemInstanceId = msg.ItemInstanceId,
			TargetItemInstanceId = msg.TargetItemInstanceId,
			OwnerSteamId = msg.OwnerSteamId,
			LiquidQueryId = id,
		};
	}

	private Question Capture(ulong requester, RemoteInventoryIntentMsg msg, long lifetime) => new(requester, msg.OwnerSteamId,
		msg.ItemInstanceId, msg.TargetItemInstanceId, msg.Kind, msg.Amount, kernel.FindItem(msg.ItemInstanceId)?.Revision ?? 0,
		kernel.FindItem(msg.TargetItemInstanceId)?.Revision ?? 0, kernel.CurrentRunEpoch, kernel.QueryRun()?.LayerIndex, time.NowMs + lifetime);

	internal bool TrackQuery(RemoteInventoryIntentMsg msg) => msg.LiquidQueryId != 0 && msg.OwnerSteamId == session.LocalSteamId
		&& msg.ItemInstanceId != msg.TargetItemInstanceId && RemoteLiquidTransferPlan.ValidAmount(msg.Kind, msg.Amount)
		&& msg.SourceLiquids.Count == 0 && msg.TargetLiquids.Count == 0
		&& _local.TryAdd(msg.LiquidQueryId, Capture(0, msg, RemotePlacementService.AnswerTimeoutMs));

	internal bool TrackAnswer(RemoteInventoryIntentMsg msg)
	{
		if (!_local.TryGetValue(msg.LiquidQueryId, out var query) || query.Answer is not null || !query.Matches(msg))
		{
			return false;
		}

		query.Answer = msg;
		return true;
	}

	internal void Answer(ulong sender, RemoteInventoryIntentMsg msg)
	{
		if (!_pending.TryGetValue(msg.LiquidQueryId, out var query) || sender != query.Owner || !query.Matches(msg))
		{
			log.LogDebug("[RemoteIntent] unmatched liquid answer {Query} from {Sender}.", msg.LiquidQueryId, sender);
			return;
		}

		_pending.Remove(msg.LiquidQueryId);
		var snapshot = characters.GetCharacterData(sender);
		var health = snapshot?.Health;
		if (query.Deadline <= time.NowMs || query.Epoch != kernel.CurrentRunEpoch || query.Layer != kernel.QueryRun()?.LayerIndex
			|| !characters.IsInWorld(sender) || !characters.IsInWorld(query.Requester) || snapshot is null
			|| !RemoteBackpackAccessPolicy.MayOperate(rules.RemoteBackpackAccess, health is not null, health?.Conscious ?? false, health?.Alive ?? false)
			|| Container(sender, query.Source) is not { } from || from.Revision != Math.Max(1UL, query.FromRevision)
			|| Container(sender, query.Receiver) is not { } to || to.Revision != Math.Max(1UL, query.ToRevision)
			|| !TryFindItem(snapshot.Items, query.Source, out var source) || source.ItemId != from.Identity.DefinitionId
			|| !TryFindItem(snapshot.Items, query.Receiver, out var receiver) || receiver.ItemId != to.Identity.DefinitionId || receiver.ItemId == "craftingbottle"
			|| !msg.SourceLiquids.TrueForAll(s => definitions.IsKnownLiquid(s.LiquidId))
			|| !msg.TargetLiquids.TrueForAll(s => definitions.IsKnownLiquid(s.LiquidId))
			|| !RemoteLiquidTransferPlan.TryBuild(msg, definitions.LiquidCapacity(source.ItemId), definitions.LiquidCapacity(receiver.ItemId),
				from.Data, to.Data, out var remaining, out var filled))
		{
			_refuse?.Invoke(msg, query.Requester, "the liquid transfer was no longer valid on the owner's inventory.");
			return;
		}

		var operation = new OperationId(msg.LiquidQueryId);
		var actor = new ActorId(sender);
		const AuthorityKind authority = AuthorityKind.HostOnly;
		var debit = new UpdateItemStateCommand(operation, actor, query.Epoch, authority, query.Source, remaining, from.Revision);
		var credit = new UpdateItemStateCommand(operation, actor, query.Epoch, authority, query.Receiver, filled, to.Revision);
		var pair = new CompositeGameCommand(operation, actor, query.Epoch, authority, [debit, credit]);
		if (!kernel.TryExecuteHostCommand(pair, sender, "remote-liquid-transfer", out _, out _,
			() => Save(query, snapshot, remaining, filled)))
		{
			_refuse?.Invoke(msg, query.Requester, "the liquid transfer could not commit both containers.");
		}
	}

	private void Save(Question query, CharacterDataMsg snapshot, ItemData remaining, ItemData filled)
	{
		var updated = PlayerCharacterAccess.CloneCharacter(snapshot);
		var changed = new List<CharacterItemMsg>(2);
		foreach (var root in updated.Items)
		{
			// Both children may be inside the SAME bag. Preserve the owner's actual
			// tree, slots and every non-liquid field, including customization.
			if (Update(root, query.Source, remaining) | Update(root, query.Receiver, filled))
			{
				changed.Add(root);
			}
		}

		store.StoreCommittedCharacter(query.Owner, updated);
		if (query.Owner != session.LocalSteamId)
		{
			foreach (var root in changed)
			{
				items.RegisterTransferredItem(query.Owner, root.InstanceId, PlayerCharacterAccess.CloneItem(root));
				items.FireItemCarriedSyncReceived(session.LocalSteamId, query.Owner, root, root.SlotIndex != -1);
			}
		}
	}

	private static bool Update(CharacterItemMsg root, ulong id, ItemData data)
	{
		var item = root;
		if (root.InstanceId != id && !TryFindItem(root.Contents, id, out item))
		{
			return false;
		}

		item.Condition = data.Condition;
		item.Liquids = [.. data.Liquids.Select(s => new LiquidStackMsg { LiquidId = s.LiquidId, Amount = s.Amount })];
		return true;
	}

	private void OnCommitted(CommittedBatch batch)
	{
		if (!_local.Remove(batch.OperationId.Value, out var query) || query.Answer is not { } before
			|| batch.Actor.Value != query.Owner || batch.RunEpoch != query.Epoch
			|| batch.Events.Count != 2 || batch.Events[0] is not ItemDataUpdatedEvent from || from.Identity.InstanceId != query.Source
			|| batch.Events[1] is not ItemDataUpdatedEvent to || to.Identity.InstanceId != query.Receiver)
		{
			return;
		}

		_committed?.Invoke(new RemoteInventoryIntentMsg
		{
			Kind = query.Kind,
			OwnerSteamId = query.Owner,
			LiquidQueryId = batch.OperationId.Value,
			ItemInstanceId = query.Source,
			TargetItemInstanceId = query.Receiver,
			Amount = query.Amount,
			BeforePour = (before.SourceLiquids, before.TargetLiquids),
			SourceLiquids = [.. from.NewData.Liquids.Select(s => new LiquidStackMsg { LiquidId = s.LiquidId, Amount = s.Amount })],
			TargetLiquids = [.. to.NewData.Liquids.Select(s => new LiquidStackMsg { LiquidId = s.LiquidId, Amount = s.Amount })],
		});
	}
}
