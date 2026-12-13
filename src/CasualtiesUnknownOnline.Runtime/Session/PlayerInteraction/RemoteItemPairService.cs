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

/// <summary>Read both live operands before either player changes an item. One operation id joins answers and replay.</summary>
internal sealed class RemoteItemPairService(ISessionControl session, PlayerCharacterAccess characters, CharacterDataStore store,
	IHostRules rules, IItemControl items, ItemKernelAuthority kernel, IConsumeSemantics definitions,
	ITimeSource time, ILogger log) : IDisposable
{
	private readonly Dictionary<ulong, Question> _pending = [];
	private readonly Dictionary<ulong, Question> _local = [];
	private readonly RemoteItemPairSettlement _settlement = new(session, store, items, kernel, definitions);
	private Action<RemoteInventoryIntentMsg>? _committed;
	private Action<RemoteInventoryIntentMsg, ulong, string>? _refuse;
	private Action<ulong, RemoteInventoryIntentMsg>? _forward;

	private sealed record Question(ulong Requester, ulong Owner, ulong TargetBody, ulong Source, ulong Receiver, RemoteInventoryIntentKind Kind,
		float Amount, ulong FromRevision, ulong ToRevision, RunEpoch Epoch, int? Layer, long Deadline)
	{
		internal ulong Recipient => TargetBody == 0 ? Owner : TargetBody;
		internal ulong Watched => Requester == Owner ? Recipient : Owner;
		internal RemoteInventoryIntentMsg Message(ulong id) => new()
		{
			Kind = Kind,
			Amount = Amount,
			OwnerSteamId = Owner,
			TargetBodySteamId = TargetBody,
			ItemInstanceId = Source,
			TargetItemInstanceId = Receiver,
			PairQueryId = id,
		};

		internal bool Matches(RemoteInventoryIntentMsg msg) => msg.OwnerSteamId == Owner && msg.ItemInstanceId == Source
			&& msg.TargetItemInstanceId == Receiver && msg.Kind == Kind && msg.Amount == Amount
			&& msg.TargetBodySteamId == TargetBody && msg.TargetContainerInstanceId == 0 && msg.SlotSelection == 0
			&& msg.LimbSelection == 0 && msg.TargetTraderPosition is null;

		internal RemoteInventoryIntentMsg? From { get; set; }
		internal RemoteInventoryIntentMsg? To { get; set; }

		internal bool Record(ulong sender, RemoteInventoryIntentMsg msg)
		{
			if (!Matches(msg) || (sender != Owner && sender != Recipient)
				|| (sender == Owner && From is not null) || (sender == Recipient && To is not null)
				|| (sender != Owner && (msg.SourceLiquids.Count != 0 || msg.SourceFavourited))
				|| (sender != Recipient && msg.TargetLiquids.Count != 0)
				|| (RemoteLiquidTransferPlan.IsPour(Kind)
					? msg.Condition != 0 || msg.SourceFavourited
					: msg.SourceLiquids.Count != 0 || msg.TargetLiquids.Count != 0 || !float.IsFinite(msg.Condition)))
			{
				return false;
			}

			if (sender == Owner)
			{
				From = msg;
			}
			if (sender == Recipient)
			{
				To = msg;
			}
			return true;
		}
	}

	internal void Bind(Action<RemoteInventoryIntentMsg> committed, Action<RemoteInventoryIntentMsg, ulong, string> refuse,
		Action<ulong, RemoteInventoryIntentMsg> forward)
	{
		_committed = committed;
		_refuse = refuse;
		_forward = forward;
		kernel.BatchCommitted += OnCommitted;
		kernel.BatchApplied += OnCommitted;
	}

	public void Dispose()
	{
		kernel.BatchCommitted -= OnCommitted;
		kernel.BatchApplied -= OnCommitted;
		_committed = null;
		_refuse = null;
		_forward = null;
		Reset();
	}

	internal void Reset()
	{
		_pending.Clear();
		_local.Clear();
	}

	internal void Tick()
	{
		ExpirePending();
		if (_local.Count != 0)
		{
			// A confirmed owner waits for the reliable verdict, even when delivery takes longer than admission.
			foreach (var (id, question) in _local.ToArray())
			{
				if (question.Epoch != kernel.CurrentRunEpoch || question.Layer != kernel.QueryRun()?.LayerIndex
					|| (question.From is null && question.To is null && question.Deadline <= time.NowMs))
				{
					_local.Remove(id);
				}
			}
		}
	}

	internal bool IsReserved(ulong id)
	{
		if (id != 0)
		{
			foreach (var query in _local.Values)
			{
				if ((query.Source == id && query.From is not null) || (query.Receiver == id && query.To is not null))
				{
					return true;
				}
			}
		}
		return false;
	}

	internal void CancelLocal(ulong id) => _local.Remove(id);

	private void Cancel(ulong id, Question query, string reason)
	{
		var cancel = query.Message(id);
		cancel.PairCancelled = true;
		_forward?.Invoke(query.Owner, cancel);
		if (query.Recipient != query.Owner)
		{
			_forward?.Invoke(query.Recipient, cancel);
		}
		_refuse?.Invoke(cancel, query.Requester, reason);
	}

	private void ExpirePending()
	{
		if (_pending.Count == 0)
		{
			return;
		}

		var now = time.NowMs;
		foreach (var id in _pending.Where(p => p.Value.Deadline <= now).Select(p => p.Key).ToArray())
		{
			if (_pending.Remove(id, out var expired))
			{
				Cancel(id, expired, "inventory confirmation timed out.");
			}
		}
	}

	internal static bool IsCrossPlayer(RemoteInventoryIntentMsg msg) => msg.TargetBodySteamId != 0 && msg.Kind is
		RemoteInventoryIntentKind.QuickTransferLiquid or RemoteInventoryIntentKind.TransferLiquid or RemoteInventoryIntentKind.CombineItems
		or RemoteInventoryIntentKind.LoadBattery or RemoteInventoryIntentKind.UnloadBattery or RemoteInventoryIntentKind.MoveContainerChildren;

	private ItemState? Held(ulong owner, ulong id)
	{
		if (kernel.FindItem(id) is not { } state)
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
		ExpirePending();
		var source = msg.ItemInstanceId;
		var target = msg.TargetItemInstanceId;
		var recipient = msg.TargetBodySteamId == 0 ? msg.OwnerSteamId : msg.TargetBodySteamId;
		if (!TryFindItem(snapshot.Items, target, out var receiver) || !MayAskOwner(msg.OwnerSteamId, original) || !MayAskOwner(recipient, receiver)
			|| _pending.Values.Any(p => p.Source == source || p.Source == target || p.Receiver == source || p.Receiver == target))
		{
			return false;
		}

		return msg.Kind switch
		{
			RemoteInventoryIntentKind.UnloadBattery => definitions.IsTool(original.ItemId) && definitions.BatterySlotCapacity(receiver.ItemId) > 0,
			RemoteInventoryIntentKind.LoadBattery => original.Contents.Count == 0 && definitions.BatteryCapacity(original.ItemId) > 0
				&& definitions.BatteryCapacity(original.ItemId) <= definitions.BatterySlotCapacity(receiver.ItemId),
			RemoteInventoryIntentKind.CombineItems => original.ItemId == receiver.ItemId && definitions.CanMergeCondition(original.ItemId),
			_ => receiver.ItemId != "craftingbottle" && IsLiquidPair(original, receiver),
		};
	}

	// An owner may register a new item before answering. Never adopt an item from a viewer's request.
	private bool MayAskOwner(ulong owner, CharacterItemMsg item) => kernel.FindItem(item.InstanceId) is null
		|| Held(owner, item.InstanceId)?.Identity.DefinitionId == item.ItemId;

	internal void Ask(ulong requester, RemoteInventoryIntentMsg msg)
	{
		var id = kernel.NextOperationId().Value;
		var query = Capture(requester, msg, RemoteIntentArbitration.LeaseMs);
		_pending[id] = query;
		_forward?.Invoke(query.Owner, query.Message(id));
		// A host-local answer may be synchronous. Each side receives an independent, empty request.
		if (query.Recipient != query.Owner && _pending.ContainsKey(id))
		{
			_forward?.Invoke(query.Recipient, query.Message(id));
		}
	}

	private Question Capture(ulong requester, RemoteInventoryIntentMsg msg, long lifetime) => new(requester, msg.OwnerSteamId, msg.TargetBodySteamId,
		msg.ItemInstanceId, msg.TargetItemInstanceId, msg.Kind, msg.Amount, kernel.FindItem(msg.ItemInstanceId)?.Revision ?? 0,
		kernel.FindItem(msg.TargetItemInstanceId)?.Revision ?? 0, kernel.CurrentRunEpoch, kernel.QueryRun()?.LayerIndex, time.NowMs + lifetime);

	internal bool TrackQuery(RemoteInventoryIntentMsg msg) => msg.PairQueryId != 0
		&& (msg.OwnerSteamId == session.LocalSteamId || msg.TargetBodySteamId == session.LocalSteamId)
		&& msg.ItemInstanceId != msg.TargetItemInstanceId && (RemoteLiquidTransferPlan.ValidAmount(msg.Kind, msg.Amount)
			|| (msg.TargetBodySteamId != 0 && msg.Kind is RemoteInventoryIntentKind.CombineItems or RemoteInventoryIntentKind.LoadBattery && msg.Amount == 0))
		&& !msg.PairReady && msg.SourceLiquids.Count == 0 && msg.TargetLiquids.Count == 0
		&& _local.TryAdd(msg.PairQueryId, Capture(0, msg, RemotePlacementService.AnswerTimeoutMs));

	internal bool TrackAnswer(RemoteInventoryIntentMsg msg) => _local.TryGetValue(msg.PairQueryId, out var query)
		&& query.Record(session.LocalSteamId, msg);

	internal void Answer(ulong sender, RemoteInventoryIntentMsg msg)
	{
		if (!_pending.TryGetValue(msg.PairQueryId, out var query) || !query.Record(sender, msg))
		{
			log.LogDebug("[RemoteIntent] unmatched pair answer {Query} from {Sender}.", msg.PairQueryId, sender);
			return;
		}

		if (query.TargetBody != 0 && !msg.PairReady)
		{
			_pending.Remove(msg.PairQueryId);
			Cancel(msg.PairQueryId, query, "an inventory owner declined the interaction.");
			return;
		}

		if (query.From is not { } sourceAnswer || query.To is not { } targetAnswer)
		{
			return;
		}

		_pending.Remove(msg.PairQueryId);
		var source = characters.GetCharacterData(query.Owner);
		var target = query.Recipient == query.Owner ? source : characters.GetCharacterData(query.Recipient);
		var health = (query.Watched == query.Owner ? source : target)?.Health;
		if (query.Deadline <= time.NowMs || query.Epoch != kernel.CurrentRunEpoch || query.Layer != kernel.QueryRun()?.LayerIndex
			|| !characters.IsInWorld(query.Watched) || !characters.IsInWorld(query.Requester) || source is null || target is null
			|| !RemoteBackpackAccessPolicy.MayOperate(rules.RemoteBackpackAccess, health is not null, health?.Conscious ?? false, health?.Alive ?? false)
			|| Held(query.Owner, query.Source) is not { } from || from.Revision != Math.Max(1UL, query.FromRevision)
			|| Held(query.Recipient, query.Receiver) is not { } to || to.Revision != Math.Max(1UL, query.ToRevision)
			|| !TryFindItem(source.Items, query.Source, out var original) || original.ItemId != from.Identity.DefinitionId
			|| !TryFindItem(target.Items, query.Receiver, out var receiver) || receiver.ItemId != to.Identity.DefinitionId
			|| (query.Kind == RemoteInventoryIntentKind.LoadBattery && original.Contents.Count != 0)
			|| !_settlement.TryCommit(sourceAnswer, targetAnswer, from, to, source, target))
		{
			Cancel(msg.PairQueryId, query, "both inventory items could no longer be confirmed.");
		}
	}

	private void OnCommitted(CommittedBatch batch)
	{
		if (!_local.Remove(batch.OperationId.Value, out var query) || (query.From ?? query.To) is not { } before
			|| batch.Actor.Value != query.Owner || batch.RunEpoch != query.Epoch || batch.Events.Count != 2
			|| batch.Events[1] is not ItemDataUpdatedEvent to || to.Identity.InstanceId != query.Receiver)
		{
			return;
		}

		var result = query.Message(batch.OperationId.Value);
		var localSource = session.LocalSteamId == query.Owner;
		if (query.Kind == RemoteInventoryIntentKind.LoadBattery)
		{
			if (batch.Events[0] is not ItemDestroyedEvent { Kind: TerminalKind.Consumed } consumed || consumed.Identity.InstanceId != query.Source)
			{
				return;
			}

			result.PairResult = localSource ? new CharacterItemMsg { InstanceId = query.Source, ItemId = consumed.Identity.DefinitionId }
				: ItemKernelCodec.ToCharacterItem(to.Identity, to.NewData);
		}
		else if (batch.Events[0] is ItemDataUpdatedEvent from && from.Identity.InstanceId == query.Source)
		{
			if (query.TargetBody == 0)
			{
				result.BeforePour = (before.SourceLiquids, before.TargetLiquids);
				result.SourceLiquids = ItemKernelCodec.ToCharacterItem(from.Identity, from.NewData).Liquids;
				result.TargetLiquids = ItemKernelCodec.ToCharacterItem(to.Identity, to.NewData).Liquids;
			}
			else
			{
				var change = localSource ? from : to;
				result.PairResult = ItemKernelCodec.ToCharacterItem(change.Identity, change.NewData);
			}
		}
		else
		{
			return;
		}

		_committed?.Invoke(result);
	}
}
