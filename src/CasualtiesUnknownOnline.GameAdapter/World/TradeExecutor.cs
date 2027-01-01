using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Applies guests' actions to the host's trader. TradeStockMachine decides
/// stock and credit changes. A guest purchase creates and registers its
/// product on the host.
/// </summary>
internal sealed class TradeExecutor(IItemControl items, ItemWorldSync itemWorld, ILogger<TradeExecutor> log)
{
	private readonly IItemControl _items = items;
	private readonly ItemWorldSync _itemWorld = itemWorld;
	private readonly ILogger<TradeExecutor> _log = log;

	/// <summary>The give claim's data judgement (the identity/ownership/repeat arms and the clamp rule) — one implementation shared with the simulation, so the tested rule is the shipped one.</summary>
	private readonly TradeGiveJudge _giveJudge = new();
	/// <summary>MeetPlayer (TraderScript.cs:107-154): the reputation re-roll — the
	/// body-state chain was computed on the acting side (deterministic) and
	/// carried; the random base and the bandage stock entry land here.</summary>
	internal void ExecuteMeetPlayer(TraderScript trader, TraderActionMsg msg)
	{
		var state = Read(trader);
		var bandageValue = Item.GetItem("bandage").value; // read once — used only by the bleeding branch
		Write(trader, TradeStockMachine.MeetPlayer(state,
			Random.Range(75f, 135f),
			msg.ReputationOffset, msg.ReputationScale, msg.ReputationPostOffset,
			msg.PlayerFlags,
			bandageValue));
	}

	/// <summary>Publish the purchased item before replying, so delivery survives a lost connection.</summary>
	internal TradePurchaseReceipts.Delivery? ExecutePurchase(TraderScript trader, TraderItemMsg offer, int quotedPrice, bool declinedByBuyer)
	{
		var stock = trader.items;
		if (stock is null)
		{
			return null;
		}
		var offerIndex = stock.FindIndex(item => MatchesOffer(item, offer));
		if (offerIndex < 0 || !TraderAccess.Available(trader))
		{
			return null;
		}

		var price = trader.ItemPrice(stock[offerIndex]);
		if (!declinedByBuyer && price != quotedPrice)
		{
			return null;
		}

		var before = Read(trader);
		var (accepted, result) = TradeStockMachine.TryPurchase(before, offerIndex, price, declinedByBuyer);
		if (!accepted)
		{
			if (result.Reputation < before.Reputation)
			{
				trader.reputation = result.Reputation;
				var line = trader.totalValueGiven == TraderScript.MAX_VALUE_GIVEN ? "traderbuyfailmaxvalue" : "traderbuyfail";
				trader.talker.Talk(Locale.GetCharacter(line, trader.character), null, false, false);
			}
			return null;
		}

		var prefab = ItemPrefabResolver.Load(offer.Id);
		if (prefab == null || !prefab.TryGetComponent<Item>(out _)) // Unity object — ==
		{
			return null;
		}

		var product = Object.Instantiate(prefab, trader.transform.position, Quaternion.identity);
		product.SetActive(true);
		var item = product.GetComponent<Item>();
		product.AddComponent<BoughtItem>();
		if (product.TryGetComponent<AmmoScript>(out var ammo) && ammo.itemType == AmmoScript.AmmoItemType.Magazine)
		{
			ammo.rounds = Random.Range((int)(ammo.maxRounds * 0.5f), ammo.maxRounds);
		}

		_itemWorld.OnItemInstantiated(item);
		var id = product.GetComponent<ItemInstanceId>()?.Id ?? 0;
		if (id == 0 || _items.FindJudgedItem(id) is not { Location.Kind: ItemLocationKind.World })
		{
			Object.Destroy(product);
			return null;
		}

		Write(trader, result);
		return new TradePurchaseReceipts.Delivery(id, before.FreeAmount == 0);
	}

	/// <summary>
	/// GiveItem (TraderScript.cs:604-639): credit the value — the item itself was destroyed on the acting
	/// side (the item domain reported it). The reported credit is a CLAIM about a live item, so it is
	/// judged against the host's own row for the item the report names (decision 265) by
	/// <see cref="TradeGiveJudge"/>: the row must exist, be live and be the reporter's own (or world
	/// content); the item's worth comes from the row's recorded state through the game's own
	/// <c>ItemInfo.GetValue</c> tables and arithmetic (<see cref="TradeStockMachine.GiveItemValue"/>); and
	/// the claim is credited as it stands but never above that number. A claim above the host's number is
	/// CLAMPED and ANSWERED (the reject marker rides the state broadcast) instead of refused, because the
	/// host's row can be a frame behind the giver's live item (condition decays every frame, latency moves
	/// the report) and neither side may lose the item over a snapshot that moved. The value half is the
	/// only game-table read here; every refusal the judge names credits nothing.
	/// </summary>
	internal bool ExecuteGiveItem(TraderScript trader, ulong sender, ulong itemInstanceId, int reportedValue)
	{
		var verdict = _giveJudge.Judge(sender, itemInstanceId, reportedValue, _items.FindJudgedItem, ValueOf);
		if (verdict.Refusal is not null || verdict.Credit <= 0)
		{
			_log.LogWarning("[Trade] {Sender}'s give of item #{InstanceId} credited nothing: {Detail}. Nothing applied.",
				sender, itemInstanceId, verdict.Detail);
			return false;
		}

		var state = Read(trader);
		var (accepted, result) = TradeStockMachine.TryGiveItem(state, verdict.Credit);
		Write(trader, result);

		if (!accepted)
		{
			_log.LogWarning("[Trade] {Sender}'s give of item #{InstanceId} credited nothing — the lifetime cap is already reached ({Detail}). Nothing applied.",
				sender, itemInstanceId, verdict.Detail);
			return false;
		}

		_giveJudge.RecordGiven(itemInstanceId);
		if (verdict.ClaimExceeded)
		{
			_log.LogWarning("[Trade] {Sender}'s give claimed more than the host's own record makes the item worth — {Detail}. Credited {Credit}, the answer rides the state broadcast.",
				sender, verdict.Detail, verdict.Credit);
			return false;
		}

		_log.LogInformation("[Trade] {Sender}'s give credited {Credit} ({Detail}).", sender, verdict.Credit, verdict.Detail);
		return true;
	}

	/// <summary>
	/// The GAME-TABLE half of the give's value: the definition's own <c>value</c> and the liquid stacks'
	/// <c>valuePerLiter</c>, read from the host's own game data and handed to the pure
	/// <see cref="TradeStockMachine.GiveItemValue"/> with the row's recorded instance state (condition,
	/// liquid amounts, ammo rounds). Refusals here are the host's inability to compute a number at all, so
	/// they are named rather than guessed at.
	/// </summary>
	private static GiveItemValue ValueOf(ItemState row)
	{
		var definition = row.Identity.DefinitionId;
		if (!Item.GlobalItems.TryGetValue(definition, out var info)) // GetItem itself indexes and throws on an unknown definition
		{
			return new GiveItemValue(0, $"the host has no item definition '{definition}' for item #{row.Identity.InstanceId}");
		}

		var liquidValue = 0f;
		foreach (var stack in row.Data.Liquids)
		{
			if (Liquids.Registry is null || !Liquids.Registry.TryGetValue(stack.LiquidId, out var liquid))
			{
				return new GiveItemValue(0, $"item #{row.Identity.InstanceId} carries liquid '{stack.LiquidId}', which is not in this host's table");
			}

			liquidValue += stack.Amount * 0.001f * liquid.valuePerLiter;
		}

		var magazine = false;
		var rounds = 0;
		var maxRounds = 0;
		var ammo = row.Data.Components.FirstOrDefault(c => c.TypeName == nameof(AmmoScript));
		if (ammo is not null)
		{
			magazine = FieldOf(ammo, "itemType") == (int)AmmoScript.AmmoItemType.Magazine;
			rounds = FieldOf(ammo, "rounds");
			maxRounds = FieldOf(ammo, "maxRounds");
		}

		return new GiveItemValue(
			TradeStockMachine.GiveItemValue(info.value, row.Data.Condition, magazine, rounds, maxRounds, liquidValue),
			null);
	}

	private static int FieldOf(ItemComponentState component, string name) =>
		component.Fields.FirstOrDefault(f => f.Name == name)?.IntValue ?? 0;

	/// <summary>Drop the session's give receipts (the session ended — the next one has its own trader states and fresh item rows).</summary>
	internal void ResetSessionState() => _giveJudge.ResetSessionState();

	/// <summary>TryHaggle (TraderScript.cs:220-265): the reputation roll and the
	/// cannibal's bite credit — the player-side effects (exp, the bitten limb)
	/// already happened on the acting side.</summary>
	internal void ExecuteHaggle(TraderScript trader)
	{
		var state = Read(trader);
		Write(trader, TradeStockMachine.Haggle(state,
			Random.Range(-25f, 25f),
			Random.Range(20f, 28f),
			Random.Range(6, 11)));
	}

	/// <summary>Threaten (TraderScript.cs:517-545): reputation cut, then the
	/// outcome roll — the free items or the hostility (the acting player's
	/// held gun lerps the roll toward success).</summary>
	internal bool ExecuteThreaten(TraderScript trader, byte flags)
	{
		var state = Read(trader);
		if (state.Reputation < 30f)
		{
			return false;
		}

		var result = TradeStockMachine.Threaten(state, (flags & TraderActionMsg.FlagHasGun) != 0,
			Random.value, Random.Range(2, 4), (flags & TraderActionMsg.FlagDune) != 0);
		Write(trader, result);
		if (trader.hostile)
		{
			trader.GetComponent<BuildingEntity>().cantHit = false;
		}

		var line = trader.hostile ? "tradercombat" : result.FreeAmount > state.FreeAmount ? "traderthreatensuccess" : "traderwarning";
		trader.talker.Talk(Locale.GetCharacter(line, trader.character), null, false, false);
		return true;
	}

	/// <summary>TryHug (TraderScript.cs:448-481): the reputation gate and the
	/// one-shot hug effects (the pushed ragdoll already happened on the acting
	/// side).</summary>
	internal void ExecuteHug(TraderScript trader, bool dirty)
	{
		var state = Read(trader);
		Write(trader, TradeStockMachine.Hug(state, dirty));
	}

	/// <summary>AskToMove (TraderScript.cs:89-104): the reputation gate and the
	/// move flag — the destination is deterministic (the move range's midpoint,
	/// TraderScript.cs:99-103), computed here against the trader's own range.</summary>
	internal void ExecuteMoveTo(TraderScript trader)
	{
		var state = Read(trader);
		var result = TradeStockMachine.MoveTo(state);
		Write(trader, result);
		if (result.DidMove)
		{
			Traverse.Create(trader).Field("desiredPos").SetValue(new Vector2((trader.MoveRange.min + trader.MoveRange.max) * 0.5f, trader.transform.position.y));
		}
	}

	internal static TradeStockState Read(TraderScript trader)
	{
		var fields = Traverse.Create(trader);
		return new TradeStockState
		{
			Reputation = trader.reputation,
			Hostility = trader.hostility,
			ValueGiven = trader.valueGiven,
			TotalValueGiven = trader.totalValueGiven,
			FreeAmount = fields.Field("freeAmount").GetValue<int>(),
			FreeDressing = fields.Field("freeDressing").GetValue<bool>(),
			DidHug = fields.Field("didHug").GetValue<bool>(),
			StartedConvo = trader.startedConvo,
			DidMove = trader.didMove,
			HaggleAmount = trader.haggleAmount,
			Character = trader.character,
			BuildHealth = fields.Field("build").GetValue<BuildingEntity>().health,
			MinHugReputation = trader.minHugReputation,
			Items = [.. trader.items.Select(CaptureOffer)],
		};
	}

	internal static void Write(TraderScript trader, TradeStockState state)
	{
		var fields = Traverse.Create(trader);
		trader.reputation = state.Reputation;
		trader.hostility = state.Hostility;
		trader.valueGiven = (int)state.ValueGiven;
		trader.totalValueGiven = (int)state.TotalValueGiven;
		fields.Field("freeAmount").SetValue(state.FreeAmount);
		fields.Field("freeDressing").SetValue(state.FreeDressing);
		fields.Field("didHug").SetValue(state.DidHug);
		trader.startedConvo = state.StartedConvo;
		trader.didMove = state.DidMove;
		trader.haggleAmount = state.HaggleAmount;
		ApplyStock(trader, state.Items);
	}

	internal static TraderItemMsg CaptureOffer(TraderItem item) => new()
	{
		Id = item.id,
		Value = item.value,
		Preference = (byte)item.preference,
		Bought = item.bought,
	};

	private static bool MatchesOffer(TraderItem item, TraderItemMsg offer) =>
		item.id == offer.Id && item.value == offer.Value && (byte)item.preference == offer.Preference && item.bought == offer.Bought;

	internal static bool ApplyStock(TraderScript trader, IReadOnlyList<TraderItemMsg> offers)
	{
		var current = trader.items;
		if (current is not null && current.Count == offers.Count)
		{
			var i = 0;
			while (i < offers.Count && MatchesOffer(current[i], offers[i]))
			{
				i++;
			}
			if (i == offers.Count)
			{
				return false;
			}
		}

		trader.items = [.. offers.Select(i => new TraderItem
		{
			id = i.Id,
			value = i.Value,
			preference = (TraderScript.TraderItemPreference)i.Preference,
			bought = i.Bought,
		})];
		return true;
	}
}
