using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Coordinates shared stock, credit and reactions. The host publishes
/// products and sends only the requester a personal receipt.
/// </summary>
internal sealed class TradeStateSync(
	IWorldControl world,
	ISessionControl session,
	IItemControl items,
	IEntitySyncControl entities,
	TradeExecutor executor,
	AdaptiveStreamRateService adaptiveRates,
	ILogger<TradeStateSync> log)
{
	private readonly IWorldControl _world = world;
	private readonly ISessionControl _session = session;
	private readonly IItemControl _items = items;
	private readonly TradeExecutor _executor = executor;
	private readonly AdaptiveStreamRateService _adaptiveRates = adaptiveRates;
	private readonly ILogger<TradeStateSync> _log = log;
	private readonly PeerSendSchedule<ValueTuple> _snapshots = new(AdaptiveStreamId.TraderStateStream);
	private readonly Dictionary<Guid, PendingTrade> _pendingRequests = [];
	private readonly List<(ulong ItemId, PendingTrade Purchase)> _pendingPickups = [];
	private readonly TradeReceipts _receipts = new();
	private readonly List<TraderScript> _provoked = [];
	private sealed record PendingTrade(TraderScript Trader, TraderItem? Offer, Body Actor, TraderActionMsg Request, Limb? BiteSite)
	{
		internal float NextRetryAt { get; set; } = Time.unscaledTime + 2f;
		internal float RetryInterval { get; set; } = 2f;
	}

	internal void BindToSession()
	{
		_world.TraderActionReceived += OnTraderActionReceived; // host: execute + broadcast
		_world.TraderStateReceived += OnTraderStateReceived; // guest: apply
	}

	internal void Unbind()
	{
		_world.TraderActionReceived -= OnTraderActionReceived;
		_world.TraderStateReceived -= OnTraderStateReceived;
	}

	internal void ResetSessionState()
	{
		_snapshots.Reset();
		_pendingRequests.Clear();
		_pendingPickups.Clear();
		_receipts.Clear();
		_provoked.Clear();
		_executor.ResetSessionState();
	}

	internal void Update()
	{
		if (_session.Role == SessionRole.Guest && _session.SessionActive)
		{
			RetryUnansweredRequests();
			if (_pendingPickups.Count > 0)
			{
				_pendingPickups.RemoveAll(delivery => TryCollectPurchase(delivery.ItemId, delivery.Purchase));
			}
			return;
		}

		if (_session.Role != SessionRole.Host || !_session.SessionActive || !_session.LocalInWorld)
		{
			return;
		}

		UpdateProvokedTraders();
		var targets = _snapshots.Due(Environment.TickCount, _adaptiveRates, _session.InWorldRemoteSteamIds());
		if (targets.Count == 0)
		{
			return;
		}

		var traders = Object.FindObjectsOfType<TraderScript>();
		_log.LogDebug("[Trade] snapshot n={N} members={M}.", traders.Length, targets.Count);
		foreach (var target in targets)
		{
			foreach (var trader in traders)
			{
				if (trader.items is not null)
				{
					_world.SendTraderState(target, BuildStateMsg(trader, 0));
				}
			}
		}
	}

	/// <summary>
	/// Local host actions are complete. A guest requests one shared decision
	/// for a trade button and retains the acting character until the reply.
	/// </summary>
	internal void OnTraderActionReported(TraderScript trader, TraderActionKind action, string itemId, ulong itemInstanceId, int itemValue,
		TraderItem? purchaseOffer)
	{
		if (!_session.SessionActive || trader == null) // Unity object — ==
		{
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			if (action == TraderActionKind.MoveTo)
			{
				RefreshTradeUi(trader);
			}
			_world.BroadcastTraderState(BuildStateMsg(trader, 0));
			_log.LogInformation("[Trade] host broadcast action={Action} trader=({X:0.0},{Y:0.0}).",
				action, trader.transform.position.x, trader.transform.position.y);
			return;
		}

		var body = PlayerCamera.main.body;
		var msg = new TraderActionMsg
		{
			Action = action,
			ItemId = itemId,
			ItemInstanceId = itemInstanceId,
			ItemValue = itemValue,
			Position = TraderLocator.ToPosition(trader.transform.position),
			Origin = TraderLocator.OriginOf(trader),
			PlayerFlags = ComputePlayerFlags(body),
		};
		if (TradeReceipts.RequiresReceipt(action))
		{
			if (purchaseOffer is not null)
			{
				if (_pendingRequests.Values.Any(pending => pending.Trader == trader && pending.Offer == purchaseOffer))
				{
					return;
				}
				msg.PurchaseOffer = TradeExecutor.CaptureOffer(purchaseOffer);
			}
			var biteSite = TraderInteraction.SelectBiteSite(body, trader, msg);
			msg.RequestId = Guid.NewGuid();
			_pendingRequests.Add(msg.RequestId, new PendingTrade(trader, purchaseOffer, body, msg, biteSite));
		}
		if (action == TraderActionKind.MeetPlayer)
		{
			(msg.ReputationOffset, msg.ReputationScale, msg.ReputationPostOffset) = ComputeReputationChain(body);
		}

		_world.SendTraderAction(msg);
		_log.LogInformation("[Trade] report action={Action} trader=({X:0.0},{Y:0.0}) item={Item} instance={Instance} value={Value}.",
			action, msg.Position.X, msg.Position.Y, itemId, itemInstanceId, itemValue);
	}

	private void RetryUnansweredRequests()
	{
		if (_pendingRequests.Count == 0)
		{
			return;
		}

		var now = Time.unscaledTime;
		foreach (var pending in _pendingRequests.Values.Where(pending => now >= pending.NextRetryAt).ToArray())
		{
			if (!CanCompleteRequest(pending))
			{
				_pendingRequests.Remove(pending.Request.RequestId);
				continue;
			}

			pending.RetryInterval = Mathf.Min(pending.RetryInterval * 2f, 8f);
			pending.NextRetryAt = now + pending.RetryInterval;
			_world.SendTraderAction(pending.Request);
		}
	}

	/// <summary>Apply the guest's trader-side change and broadcast the current stock and values.</summary>
	private void OnTraderActionReceived(ulong sender, TraderActionMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		var trader = TraderLocator.FindAt(msg.Position, msg.Origin);
		if (TradeReceipts.RequiresReceipt(msg.Action))
		{
			FinishRequest(sender, trader, msg);
			return;
		}

		if (trader == null) // Unity object — ==
		{
			_log.LogWarning("[Trade] trader not found at ({X:0.0},{Y:0.0}) — dropped.", msg.Position.X, msg.Position.Y);
			return;
		}

		var accepted = TraderAccess.Available(trader) && msg.Action switch
		{
			TraderActionKind.MeetPlayer => Execute(() => _executor.ExecuteMeetPlayer(trader, msg), true),
			TraderActionKind.GiveItem => _executor.ExecuteGiveItem(trader, sender, msg.ItemInstanceId, msg.ItemValue),
			TraderActionKind.Threaten => _executor.ExecuteThreaten(trader, msg.PlayerFlags),
			_ => false,
		};

		_world.BroadcastTraderState(BuildStateMsg(trader, accepted ? (byte)0 : (byte)msg.Action));
		RefreshTradeUi(trader);
		_log.LogInformation("[Trade] executed action={Action} by={Sender} trader=({X:0.0},{Y:0.0}) acceptedAsClaimed={Accepted} rep={Rep} items={N}.",
			msg.Action, sender, msg.Position.X, msg.Position.Y, accepted, trader.reputation, trader.items.Count);
	}

	private void FinishRequest(ulong actor, TraderScript? trader, TraderActionMsg msg)
	{
		if (_receipts.Resolve(actor, msg, offer => trader != null && HarmonyTraverse.HasLiveWorld
			? _executor.ExecutePurchase(trader, offer, msg.ItemValue, msg.Action == TraderActionKind.PurchaseDeclined)
			: null, () => trader != null && HarmonyTraverse.HasLiveWorld ? TradeExecutor.Interact(trader, msg) : TraderReaction.None) is not { } result)
		{
			return;
		}

		if (result.FirstReport && trader != null) // Unity object — ==
		{
			_world.BroadcastTraderState(BuildStateMsg(trader, 0));
		}
		_world.SendTraderState(actor, result.Receipt);

		if (!result.FirstReport)
		{
			return;
		}

		if (trader != null) // Unity object — ==
		{
			RefreshTradeUi(trader);
			TraderInteraction.Speak(trader, result.Receipt.Reaction);
			if (result.Receipt.RewardBuyer)
			{
				trader.talker.Talk(Locale.GetCharacter("traderbuy", trader.character), null, false, false);
			}
		}
		_log.LogInformation("[Trade] executed action={Action} by={Actor} trader=({X:0.0},{Y:0.0}) acceptedAsClaimed={Accepted} request={Request} item={Item} balance={Credit} rep={Rep}.",
			msg.Action, actor, msg.Position.X, msg.Position.Y, result.Receipt.RejectedAction == 0, msg.RequestId, result.Receipt.PurchasedItemId,
			trader == null ? -1 : trader.valueGiven, trader == null ? -1f : trader.reputation);
	}

	/// <summary>Apply shared stock or consume one receipt on its original character.</summary>
	private void OnTraderStateReceived(TraderStateMsg msg)
	{
		if (_session.Role == SessionRole.Host)
		{
			return;
		}

		if (msg.RequestId != Guid.Empty)
		{
			ApplyReceipt(msg);
			return;
		}

		var trader = TraderLocator.FindAt(msg.Position, msg.Origin);
		if (trader == null) // Unity object — ==
		{
			_log.LogWarning("[Trade] apply: trader not found at ({X:0.0},{Y:0.0}) — dropped.", msg.Position.X, msg.Position.Y);
			return;
		}

		var localTotalBefore = trader.totalValueGiven;
		var fields = Traverse.Create(trader);
		var visibleFieldsChanged = trader.reputation != msg.Reputation || trader.valueGiven != msg.ValueGiven
			|| trader.hostile != (msg.Hostility >= 100f) || trader.didMove != msg.DidMove || trader.haggleAmount != msg.HaggleAmount
			|| localTotalBefore != msg.TotalValueGiven || fields.Field("freeAmount").GetValue<int>() != msg.FreeAmount
			|| fields.Field("freeDressing").GetValue<bool>() != msg.FreeDressing;
		trader.reputation = msg.Reputation;
		trader.hostility = msg.Hostility;
		trader.valueGiven = msg.ValueGiven;
		trader.totalValueGiven = msg.TotalValueGiven;
		fields.Field("freeAmount").SetValue(msg.FreeAmount);
		fields.Field("freeDressing").SetValue(msg.FreeDressing);
		fields.Field("didHug").SetValue(msg.DidHug);
		trader.didMove = msg.DidMove;
		if (msg.MoveTarget is { } target)
		{
			fields.Field("desiredPos").SetValue(new Vector2(target.X, target.Y));
		}
		trader.startedConvo = msg.StartedConvo;
		trader.haggleAmount = msg.HaggleAmount;
		var stockChanged = TradeExecutor.ApplyStock(trader, msg.Items);

		if (msg.RejectedAction == (byte)TraderActionKind.GiveItem)
		{
			// A give's marker means "the claim was not taken as it stood": 0 credit is a refusal, a
			// positive delta is the host's own lower number (the item's row is a frame behind).
			var applied = msg.TotalValueGiven - localTotalBefore;
			_log.LogInformation("[Trade] rejected action={Reject} — the host did not take this client's give credit as it stood: it applied {Applied} (local totalValueGiven {Local}, authoritative {Authoritative}); no rollback surface remains for this action.",
				msg.RejectedAction, applied, localTotalBefore, msg.TotalValueGiven);
		}

		if (visibleFieldsChanged || stockChanged)
		{
			RefreshTradeUi(trader);
		}
	}

	private void ApplyReceipt(TraderStateMsg msg)
	{
		if (!_pendingRequests.TryGetValue(msg.RequestId, out var pending))
		{
			return;
		}

		_pendingRequests.Remove(msg.RequestId);
		var camera = PlayerCamera.main;
		if (camera == null || pending.Actor == null || camera.body != pending.Actor || !pending.Actor.alive) // Unity objects — ==
		{
			return;
		}

		if (pending.Request.Action is not (TraderActionKind.Purchase or TraderActionKind.PurchaseDeclined))
		{
			if (pending.Trader != null)
			{
				TraderInteraction.Apply(camera, pending.Trader, pending.BiteSite, msg.Reaction);
			}
			return;
		}
		if (msg.PurchasedItemId == 0)
		{
			camera.PlayUISound(PlayerCamera.UISoundType.Deny, 1f);
			return;
		}

		camera.PlayUISound(PlayerCamera.UISoundType.Click, 1f);
		if (msg.RewardBuyer)
		{
			pending.Actor.happiness += 0.75f;
			pending.Actor.skills.AddExp(2, 1f);
		}
		if (!TryCollectPurchase(msg.PurchasedItemId, pending))
		{
			_pendingPickups.Add((msg.PurchasedItemId, pending));
		}
	}

	private bool TryCollectPurchase(ulong itemId, PendingTrade purchase)
	{
		if (!CanCompleteRequest(purchase))
		{
			return true;
		}

		if (_items.FindJudgedItem(itemId) is not { } row)
		{
			return false;
		}
		if (row.Location.Kind != ItemLocationKind.World)
		{
			return true;
		}
		if (!ItemInstanceId.TryFindItem(itemId, out var item))
		{
			return false;
		}

		if (ItemWorldSync.IsStandaloneWorldItem(item))
		{
			purchase.Actor.AutoPickUpItem(item);
		}
		return true;
	}

	private static bool CanCompleteRequest(PendingTrade purchase) =>
		purchase.Trader != null && purchase.Actor != null && purchase.Actor.alive && PlayerCamera.main != null && PlayerCamera.main.body == purchase.Actor // Unity objects — ==
		&& Vector2.Distance(purchase.Actor.transform.position, purchase.Trader.transform.position) < 6f;
	private static void RefreshTradeUi(TraderScript trader)
	{
		var camera = PlayerCamera.main;
		if (camera == null || !camera.tradeMenu.activeSelf || camera.currentTrader != trader) // Unity objects — ==
		{
			return;
		}

		if (!TraderAccess.CanReach(camera, trader))
		{
			camera.ToggleTradeMenu();
			return;
		}

		camera.traderMoveButon.SetActive(trader.farEnoughToMove && !trader.didMove);
		camera.UpdateTradeTexts();
		camera.RefreshTraderInventories();
	}

	// Native hostility advances only in the host camera's render callback and
	// only near the host body. Cover a distant visitor at the same rate, once
	// per trader, and share the transition even between periodic snapshots.
	private void UpdateProvokedTraders()
	{
		for (var i = _provoked.Count - 1; i >= 0; i--)
		{
			var trader = _provoked[i];
			if (trader == null || trader.reputation >= 30f || !trader.isActiveAndEnabled)
			{
				_provoked.RemoveAt(i);
				continue;
			}

			if (!trader.hostile)
			{
				if (TraderAccess.Available(trader) && TraderAccess.HasDistantVisitor(trader, entities.RemotePlayers))
				{
					trader.hostility = Mathf.MoveTowards(trader.hostility, 100f, Time.deltaTime * 5f);
				}
				if (!trader.hostile)
				{
					continue;
				}

				trader.GetComponent<BuildingEntity>().cantHit = false;
				trader.talker.Talk(Locale.GetCharacter("tradercombat", trader.character), null, false, false);
			}

			_provoked.RemoveAt(i);
			_world.BroadcastTraderState(BuildStateMsg(trader, 0));
			RefreshTradeUi(trader);
		}
	}

	private TraderStateMsg BuildStateMsg(TraderScript trader, byte rejectedAction)
	{
		if (trader.reputation < 30f && !trader.hostile && !_provoked.Contains(trader))
		{
			_provoked.Add(trader);
		}
		var fields = Traverse.Create(trader);
		return new()
		{
			Position = TraderLocator.ToPosition(trader.transform.position),
			Origin = TraderLocator.OriginOf(trader),
			MoveTarget = TraderLocator.ToPosition(fields.Field("desiredPos").GetValue<Vector2>()),
			Reputation = trader.reputation,
			Hostility = trader.hostility,
			ValueGiven = trader.valueGiven,
			TotalValueGiven = trader.totalValueGiven,
			FreeAmount = (byte)fields.Field("freeAmount").GetValue<int>(),
			FreeDressing = fields.Field("freeDressing").GetValue<bool>(),
			DidHug = fields.Field("didHug").GetValue<bool>(),
			DidMove = trader.didMove,
			StartedConvo = trader.startedConvo,
			HaggleAmount = trader.haggleAmount,
			RejectedAction = rejectedAction,
			Items = [.. trader.items.Select(TradeExecutor.CaptureOffer)],
		};
	}

	/// <summary>The acting player's state bits the trader's methods read (MeetPlayer's
	/// bandage + hostility, Threaten's success lerp, TryHug's failure gate).</summary>
	private static byte ComputePlayerFlags(Body body)
	{
		var flags = 0;
		if (body.totalBleedSpeed > 0.001f)
		{
			flags |= TraderActionMsg.FlagBleeding;
		}

		if (body.HoldingItem(body.handSlot) && body.GetItem(body.handSlot)?.Stats.HasTag("gun") == true)
		{
			flags |= TraderActionMsg.FlagHasGun;
		}

		if (body.dirtyness > 50f)
		{
			flags |= TraderActionMsg.FlagDirty;
		}

		if (body.charType == 2)
		{
			flags |= TraderActionMsg.FlagDune;
		}

		return (byte)flags;
	}

	/// <summary>
	/// The MeetPlayer reputation chain (TraderScript.cs:112-137), split around the
	/// mindWipe ×0.7: the pre-scale additions, the scale and the post-scale
	/// additions — reputation = (base + Offset) × Scale + PostOffset. Deterministic
	/// (no random), so the acting side computes it from its own body.
	/// </summary>
	private static (float Offset, float Scale, float PostOffset) ComputeReputationChain(Body body)
	{
		var offset = body.skills.INTFrom10 * 4f;
		offset += WorldGeneration.GetRunSettingFloat("traderrepoffset");
		if (body.talker.impairedSpeech)
		{
			offset -= 20f;
		}

		if (body.disfigured)
		{
			offset -= 5f;
		}

		if (body.dirtyness > 50f)
		{
			offset -= body.dirtyness * 0.25f;
		}

		if (body.HoldingItem(body.handSlot) && body.GetItem(body.handSlot)?.Stats.HasTag("gun") == true)
		{
			offset -= 20f; // the reputation half of the gun penalty (hostility travels via the HasGun flag)
		}

		var scale = body.mindWipe != null ? 0.7f : 1f; // Unity object — ==
		var post = -(100f - body.brainHealth) * 0.5f;
		post += body.happiness * 0.5f;
		if (body.hearingLoss > 50f)
		{
			post -= 20f;
		}

		return (offset, scale, post);
	}

	private static bool Execute(Action action, bool accepted)
	{
		action();
		return accepted;
	}
}
