using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Coordinates host-authoritative stock and credit. Guests report local
/// interaction effects. Purchases request a sale and the host publishes the
/// product before sending the buyer a pickup receipt.
/// </summary>
internal sealed class TradeStateSync(
	IWorldControl world,
	ISessionControl session,
	IItemControl items,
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
	private float _lastSnapshot;
	private readonly Dictionary<Guid, PendingPurchase> _pendingPurchases = [];
	private readonly List<(ulong ItemId, PendingPurchase Purchase)> _pendingPickups = [];
	private readonly TradePurchaseReceipts _purchaseReceipts = new();
	private sealed record PendingPurchase(TraderScript Trader, TraderItem Offer, Body Buyer, TraderActionMsg Request)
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
		_lastSnapshot = 0;
		_pendingPurchases.Clear();
		_pendingPickups.Clear();
		_purchaseReceipts.Clear();
		_executor.ResetSessionState();
	}

	internal void Update()
	{
		if (_session.Role == SessionRole.Guest && _session.SessionActive)
		{
			RetryUnansweredPurchases();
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

		var snapshotIntervalMs = _adaptiveRates.GetSendIntervalMs(
			AdaptiveStreamId.TraderStateStream,
			_session.Members
				.Where(m => m.InWorld && m.SteamId != _session.LocalSteamId)
				.Select(m => m.SteamId));
		if (Time.unscaledTime - _lastSnapshot <= snapshotIntervalMs / 1000f)
		{
			return;
		}

		_lastSnapshot = Time.unscaledTime;
		var traders = Object.FindObjectsOfType<TraderScript>(); // Unity object — the game's own registry
		_log.LogDebug("[Trade] snapshot n={N} members={M}.", traders.Length, _session.Members.Count());
		foreach (var member in _session.Members)
		{
			if (!member.InWorld)
			{
				continue;
			}

			foreach (var trader in traders)
			{
				if (trader.items is not null)
				{
					_world.SendTraderState(member.SteamId, BuildStateMsg(trader, 0));
				}
			}
		}
	}

	/// <summary>
	/// The patch-bridge entry: a trader interaction ran locally (the full game
	/// method). Host: the state is already authoritative — broadcast the
	/// overwrite. Guest: report it — the host executes the trader-side change
	/// and broadcasts; the acting side's provisional state is overwritten.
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
		if (purchaseOffer is not null)
		{
			if (_pendingPurchases.Values.Any(pending => pending.Trader == trader && pending.Offer == purchaseOffer))
			{
				return;
			}
			msg.PurchaseId = Guid.NewGuid();
			msg.PurchaseOffer = TradeExecutor.CaptureOffer(purchaseOffer);
			_pendingPurchases.Add(msg.PurchaseId, new PendingPurchase(trader, purchaseOffer, body, msg));
		}
		if (action == TraderActionKind.MeetPlayer)
		{
			(msg.ReputationOffset, msg.ReputationScale, msg.ReputationPostOffset) = ComputeReputationChain(body);
		}

		_world.SendTraderAction(msg);
		_log.LogInformation("[Trade] report action={Action} trader=({X:0.0},{Y:0.0}) item={Item} instance={Instance} value={Value}.",
			action, msg.Position.X, msg.Position.Y, itemId, itemInstanceId, itemValue);
	}

	private void RetryUnansweredPurchases()
	{
		if (_pendingPurchases.Count == 0)
		{
			return;
		}

		var now = Time.unscaledTime;
		foreach (var pending in _pendingPurchases.Values.Where(pending => now >= pending.NextRetryAt).ToArray())
		{
			if (!CanCollectPurchase(pending))
			{
				_pendingPurchases.Remove(pending.Request.PurchaseId);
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
		if (msg.Action == TraderActionKind.Purchase)
		{
			FinishPurchaseReport(sender, trader, msg);
			return;
		}

		if (trader == null) // Unity object — ==
		{
			_log.LogWarning("[Trade] trader not found at ({X:0.0},{Y:0.0}) — dropped.", msg.Position.X, msg.Position.Y);
			return;
		}

		var accepted = msg.Action switch
		{
			TraderActionKind.MeetPlayer => Execute(() => _executor.ExecuteMeetPlayer(trader, msg), true),
			TraderActionKind.PurchaseDeclined => Execute(() => _executor.ApplyPurchaseDecline(trader, msg.ItemId), true),
			TraderActionKind.GiveItem => _executor.ExecuteGiveItem(trader, sender, msg.ItemInstanceId, msg.ItemValue),
			TraderActionKind.Haggle => Execute(() => _executor.ExecuteHaggle(trader), true),
			TraderActionKind.Threaten => Execute(() => _executor.ExecuteThreaten(trader, (msg.PlayerFlags & TraderActionMsg.FlagHasGun) != 0), true),
			TraderActionKind.Hug => Execute(() => _executor.ExecuteHug(trader, (msg.PlayerFlags & TraderActionMsg.FlagDirty) != 0), true),
			TraderActionKind.MoveTo => Execute(() => _executor.ExecuteMoveTo(trader), true),
			_ => false,
		};

		_world.BroadcastTraderState(BuildStateMsg(trader, accepted ? (byte)0 : (byte)msg.Action));
		RefreshTradeUi(trader);
		_log.LogInformation("[Trade] executed action={Action} by={Sender} trader=({X:0.0},{Y:0.0}) acceptedAsClaimed={Accepted} rep={Rep} items={N}.",
			msg.Action, sender, msg.Position.X, msg.Position.Y, accepted, trader.reputation, trader.items.Count);
	}

	private void FinishPurchaseReport(ulong buyer, TraderScript? trader, TraderActionMsg msg)
	{
		if (_purchaseReceipts.Resolve(buyer, msg, offer => trader != null && HarmonyTraverse.HasLiveWorld
			? _executor.ExecutePurchase(trader, offer, msg.ItemValue)
			: null) is not { } result)
		{
			return;
		}

		if (result.FirstReport && trader != null) // Unity object — ==
		{
			_world.BroadcastTraderState(BuildStateMsg(trader, 0));
		}
		_world.SendTraderState(buyer, result.Receipt);

		if (!result.FirstReport)
		{
			return;
		}

		if (trader != null) // Unity object — ==
		{
			RefreshTradeUi(trader);
			if (result.Receipt.RewardBuyer)
			{
				trader.talker.Talk(Locale.GetCharacter("traderbuy", trader.character), null, false, false);
			}
		}
		_log.LogInformation("[Trade] executed action=Purchase by={Buyer} trader=({X:0.0},{Y:0.0}) acceptedAsClaimed={Accepted} purchase={Purchase} item={Item}.",
			buyer, msg.Position.X, msg.Position.Y, result.Receipt.RejectedAction == 0, msg.PurchaseId, result.Receipt.PurchasedItemId);
	}

	/// <summary>Apply a full trader state or resolve one local purchase receipt.</summary>
	private void OnTraderStateReceived(TraderStateMsg msg)
	{
		if (_session.Role == SessionRole.Host)
		{
			return;
		}

		if (msg.PurchaseId != Guid.Empty)
		{
			ApplyPurchaseReceipt(msg);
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

	private void ApplyPurchaseReceipt(TraderStateMsg msg)
	{
		if (!_pendingPurchases.TryGetValue(msg.PurchaseId, out var purchase))
		{
			return;
		}

		_pendingPurchases.Remove(msg.PurchaseId);
		var camera = PlayerCamera.main;
		if (camera == null || purchase.Buyer == null || camera.body != purchase.Buyer || !purchase.Buyer.alive) // Unity objects — ==
		{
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
			purchase.Buyer.happiness += 0.75f;
			purchase.Buyer.skills.AddExp(2, 1f);
		}
		if (!TryCollectPurchase(msg.PurchasedItemId, purchase))
		{
			_pendingPickups.Add((msg.PurchasedItemId, purchase));
		}
	}

	private bool TryCollectPurchase(ulong itemId, PendingPurchase purchase)
	{
		if (!CanCollectPurchase(purchase))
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
			purchase.Buyer.AutoPickUpItem(item);
		}
		return true;
	}

	private static bool CanCollectPurchase(PendingPurchase purchase) =>
		purchase.Trader != null && purchase.Buyer != null && purchase.Buyer.alive // Unity objects — ==
		&& Vector2.Distance(purchase.Buyer.transform.position, purchase.Trader.transform.position) < 6f;
	private static void RefreshTradeUi(TraderScript trader)
	{
		var camera = PlayerCamera.main;
		if (camera == null || !camera.tradeMenu.activeSelf || camera.currentTrader != trader) // Unity objects — ==
		{
			return;
		}

		camera.RefreshTraderInventories();
		camera.UpdateTradeTexts();
	}

	private static TraderStateMsg BuildStateMsg(TraderScript trader, byte rejectedAction)
	{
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
