using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.HostRules;
using CasualtiesUnknownOnline.Runtime.Time;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Host half of the native remote-inventory intents. The viewer's own client
/// produced the intent from the game's drag pipeline; this service decides only
/// what is genuinely the host's: the session permission policy, membership, the
/// ownership fact, the destination body, first-writer-wins arbitration between
/// competing peers, and the forward to the client that owns the real items.
/// Operations that write two items query their holders and settle both changes together.
/// </summary>
internal sealed class PlayerRemoteInventoryIntentService(
	ISessionControl session,
	PacketSender sender,
	PlayerCharacterAccess characters,
	IHostRules hostRules,
	IPlayerInteractionVisibility visibility,
	PlayerItemUseService itemUse,
	PlayerInventoryTakeService take,
	RemotePlacementService placement,
	ITimeSource time,
	ILogger log,
	RemoteItemPairService pairs) : IDisposable
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly PlayerCharacterAccess _characters = characters;
	private readonly IHostRules _hostRules = hostRules;
	private readonly IPlayerInteractionVisibility _visibility = visibility;
	private readonly PlayerItemUseService _itemUse = itemUse;
	private readonly PlayerInventoryTakeService _take = take;
	private readonly RemotePlacementService _placement = placement;
	private readonly ITimeSource _time = time;
	private readonly ILogger _log = log;

	/// <summary>One item is being operated on by this requester until the lease expires (first-writer-wins).</summary>
	private readonly RemoteIntentArbitration _arbitration = new();

	/// <summary>A host-validated native intent must be replayed on the owner's own local body.</summary>
	public event Action<RemoteInventoryIntentMsg>? IntentReceived;

	internal void Bind() => pairs.Bind(msg => IntentReceived?.Invoke(msg), Refuse, Forward);

	internal bool IsReserved(ulong id) => pairs.IsReserved(id);

	public void FireRemoteInventoryIntentReceived(RemoteInventoryIntentMsg msg)
	{
		if (msg.PairCancelled)
		{
			pairs.CancelLocal(msg.PairQueryId);
			return;
		}

		if (msg.PairQueryId != 0 ? pairs.TrackQuery(msg) : !RemoteLiquidTransferPlan.IsPour(msg.Kind))
		{
			IntentReceived?.Invoke(msg);
		}
	}

	internal void Tick() => pairs.Tick();

	internal void Reset()
	{
		pairs.Reset();
		_arbitration.Clear();
	}

	public void Dispose() => pairs.Dispose();

	/// <summary>Viewer side: report one intent captured from the local drag release.</summary>
	public bool SendRemoteInventoryIntent(RemoteInventoryIntentMsg msg)
	{
		if (!_session.SessionActive || !_session.LocalInWorld)
		{
			_log.LogDebug("[RemoteIntent] {Kind} not sent: the local player is not in a live session world (active {Active}, in world {InWorld}).",
				msg.Kind, _session.SessionActive, _session.LocalInWorld);
			return false;
		}

		// The owner answers a host query about its OWN inventory, not a new gesture.
		if (msg.PairQueryId != 0)
		{
			if (!pairs.TrackAnswer(msg))
			{
				return false;
			}
		}
		else
		{
			// Check the other player from the actor's own view. A giver owns the source item.
			var target = msg.OwnerSteamId == _session.LocalSteamId ? msg.TargetBodySteamId : msg.OwnerSteamId;
			if (!_visibility.HasLineOfSight(_session.LocalSteamId, target))
			{
				_log.LogInformation("[RemoteIntent] refused locally {Kind}: {Requester} cannot see {Target} on this client.",
					msg.Kind, _session.LocalSteamId, target);
				return false;
			}
		}

		var sent = _session.Role == SessionRole.Host
			? HandleRemoteInventoryIntentRequest(_session.LocalSteamId, msg)
			: _sender.TrySend(_session.HostSteamId, NetMsg.RemoteInventoryIntentRequest, msg);
		if (!sent && msg.PairQueryId != 0)
		{
			pairs.CancelLocal(msg.PairQueryId);
		}
		return sent;
	}

	/// <summary>
	/// Refuse an intent AND answer the client that performed it. Every refusal on this path answers, because a
	/// gesture whose only referee is the host leaves the actor's screen identical to one that silently did nothing.
	/// The reason is the SAME sentence the host logs — two wordings for one refusal is how the two ends stop
	/// agreeing — and a refusal of the host's OWN gesture sends nothing: that client already printed it.
	/// </summary>
	private void Refuse(RemoteInventoryIntentMsg msg, ulong requester, string reason)
	{
		_log.LogWarning("[RemoteIntent] refused {Kind}: {Reason}", msg.Kind, reason);
		if (requester == _session.LocalSteamId)
		{
			return;
		}

		_sender.Send(requester, NetMsg.InventoryIntentRefused, new PlayerInventoryIntentRefusedMsg
		{
			Kind = (int)msg.Kind,
			ItemInstanceId = msg.ItemInstanceId,
			Reason = reason,
		});
	}

	/// <summary>Host only: a native inventory intent arrived — the guest→host wire and the host's own client share this path.</summary>
	public bool HandleRemoteInventoryIntentRequest(ulong requester, RemoteInventoryIntentMsg msg)
	{
		if (msg.PairCancelled || _session.Role != SessionRole.Host || !_session.SessionActive || !_session.LocalInWorld)
		{
			return false;
		}

		if (msg.PairQueryId != 0)
		{
			pairs.Answer(requester, msg);
			return true;
		}

		var owner = msg.OwnerSteamId;
		var cross = RemoteItemPairService.IsCrossPlayer(msg);
		// One participant must be the requester. Never relay an operation between two other inventories.
		if (msg.PairReady || msg.Condition != 0f || msg.SourceFavourited || msg.SourceLiquids.Count != 0 || msg.TargetLiquids.Count != 0
			|| (cross && (owner == msg.TargetBodySteamId || (requester != owner && requester != msg.TargetBodySteamId))))
		{
			Refuse(msg, requester, "invalid participants or unsolicited item state.");
			return false;
		}

		var ownerIsTheSender = msg.Kind == RemoteInventoryIntentKind.GiveToBody || (cross && owner == requester);
		if (owner == 0 || msg.ItemInstanceId == 0 || ownerIsTheSender != (owner == requester))
		{
			_log.LogWarning("[RemoteIntent] refused {Kind}: invalid owner/requester/item ({Owner}/{Requester}/{Item}).",
				msg.Kind, owner, requester, msg.ItemInstanceId);
			return false;
		}

		// Both carried and ground items need one unambiguous destination before either can be forwarded.
		if (msg.Kind == RemoteInventoryIntentKind.GiveToBody && (msg.TargetBodySteamId == 0 || msg.TargetBodySteamId == requester
			|| (msg.TargetSlotIndex >= 0) == (msg.TargetContainerInstanceId != 0) || msg.TargetContainerInstanceId == msg.ItemInstanceId))
		{
			Refuse(msg, requester, $"invalid give destination: player {msg.TargetBodySteamId}, slot {msg.TargetSlotIndex}, container {msg.TargetContainerInstanceId}.");
			return false;
		}

		if (!RemoteBackpackAccessPolicy.MayOpen(_hostRules.RemoteBackpackAccess))
		{
			Refuse(msg, requester, "host rule RemoteBackpackAccess=deny forbids all remote inventory manipulation.");
			return false;
		}

		// Both ends of the move have to be in the world: for the take direction that is the item's owner and the
		// requester, and for the give direction it is the sender and the DESTINATION body — which is a different
		// player from the requester, so it is checked separately rather than assumed.
		if (!_characters.IsInWorld(owner) || !_characters.IsInWorld(requester)
			|| (ownerIsTheSender && !_characters.IsInWorld(msg.TargetBodySteamId)))
		{
			Refuse(msg, requester, $"{owner}, {requester} or the destination body {msg.TargetBodySteamId} is not in-world.");
			return false;
		}

		var source = _characters.GetCharacterData(owner);
		if (source is null)
		{
			Refuse(msg, requester, $"no character snapshot for {owner}.");
			return false;
		}

		// The rule judges the OTHER player — the one whose inventory is touched. For the take direction
		// that is the owner; for the give direction the item belongs to the requester, so the other player
		// is the DESTINATION body, which is a different player and therefore read separately. The middle
		// value opens a conscious owner's view but refuses every operation on it; the host enforces that
		// here, behind whatever the actor's client already refused locally.
		var watched = ownerIsTheSender ? msg.TargetBodySteamId : owner;
		var watchedHealth = (ownerIsTheSender ? _characters.GetCharacterData(watched) : source)?.Health;
		if (!RemoteBackpackAccessPolicy.MayOperate(
			_hostRules.RemoteBackpackAccess,
			watchedHealth is not null,
			watchedHealth?.Conscious ?? false,
			watchedHealth?.Alive ?? false))
		{
			Refuse(msg, requester,
				$"{watched} {RemoteBackpackAccessPolicy.DescribeState(watchedHealth is not null, watchedHealth?.Conscious ?? false, watchedHealth?.Alive ?? false)}; host rule RemoteBackpackAccess=unconscious_or_dead allows operating only an unconscious or dead player's backpack.");
			return false;
		}

		var transfer = msg.Kind is RemoteInventoryIntentKind.GiveToBody or RemoteInventoryIntentKind.TransferToBody;
		if (transfer && (msg.TargetItemInstanceId == msg.ItemInstanceId
			|| (msg.TargetSlotIndex < 0 && msg.TargetItemInstanceId != 0)
			|| (msg.TargetSlotIndex >= 0 && (_characters.GetCharacterData(msg.TargetBodySteamId) is not { } destination
				|| !ItemDestinationResolver.MatchesSlot(destination, msg.TargetSlotIndex, msg.TargetItemInstanceId)))))
		{
			Refuse(msg, requester, "the destination slot or its occupant changed before release.");
			return false;
		}

		var paired = RemoteLiquidTransferPlan.IsPour(msg.Kind) || msg.Kind is RemoteInventoryIntentKind.CombineItems
			or RemoteInventoryIntentKind.LoadBattery or RemoteInventoryIntentKind.UnloadBattery;
		if (!(paired ? pairs.TryReadOperand(owner, source, msg.ItemInstanceId, out var original)
			: TryFindItem(source.Items, msg.ItemInstanceId, out original)))
		{
			// A GROUND item is the one case where the sender legitimately does not carry what it names: the player dragged a world item onto the
			// teammate, and the item's custody row is `World`. The hand-over stays ONE move — the receiving player's own client picks up the world
			// object it already holds (a synced world item exists on every client), which runs the game's native pickup with its own guards and its
			// own sound. That is the rule decision 270 already set: the affected player's client runs the native call. No intermediate slot, no item
			// payload on the wire, and the row moves once (World → Carried(receiver)) from the receiver's own pickup report.
			if (msg.Kind == RemoteInventoryIntentKind.GiveToBody && _take.IsWorldItem(msg.ItemInstanceId))
			{
				if (!_arbitration.TryAdmit(requester, msg.ItemInstanceId, _time.NowMs, out _, msg.TargetItemInstanceId))
				{
					return false;
				}

				ForwardWorldPickupToDestination(msg);
				return true;
			}

			Refuse(msg, requester, $"{owner} has no item instance {msg.ItemInstanceId}.");
			return false;
		}

		if (cross)
		{
			return HandleCrossPlayer(requester, msg, original);
		}

		if (!TryValidateOperands(msg, source, original, requester, out var refusal))
		{
			Refuse(msg, requester, refusal);
			return false;
		}

		var pour = RemoteLiquidTransferPlan.IsPour(msg.Kind);
		if (pour && !pairs.CanAsk(msg, source, original))
		{
			Refuse(msg, requester, "both items must be liquid containers of this owner, with no outstanding pour.");
			return false;
		}

		if (!_arbitration.TryAdmit(requester, msg.ItemInstanceId, _time.NowMs, out var holder, pour || transfer ? msg.TargetItemInstanceId : 0))
		{
			// A competing continuous intent would write this line on every frame it is
			// held, so it keeps the frequency rule too: Debug for a continuous kind,
			// Information for a discrete one.
			if (msg.Kind.IsContinuousGesture())
			{
				_log.LogDebug("[RemoteIntent] refused {Kind} for item {Item}: first-writer-wins — {Holder} is already operating it.",
					msg.Kind, msg.ItemInstanceId, holder);
			}
			else
			{
				_log.LogInformation("[RemoteIntent] refused {Kind} for item {Item}: first-writer-wins — {Holder} is already operating it.",
					msg.Kind, msg.ItemInstanceId, holder);
			}

			return false;
		}

		if (msg.Kind.IsContinuousGesture())
		{
			// The while-dragging drain tick arrives every frame: its accepted path
			// logs at Debug and only a refusal keeps the Information line, which is
			// the level rule for a high-frequency trigger.
			_log.LogDebug("[RemoteIntent] {Requester} → {Owner} {Kind} (item {Item}, amount {Amount}).",
				requester, owner, msg.Kind, msg.ItemInstanceId, msg.Amount);
		}
		else
		{
			_log.LogInformation("[RemoteIntent] {Requester} → {Owner} {Kind} (item {Item}, container {Container}, slot {Slot}, body {Body}, limb {Limb}, target item {TargetItem}, trader {Trader}).",
				requester, owner, msg.Kind, msg.ItemInstanceId, msg.TargetContainerInstanceId, msg.TargetSlotIndex, msg.TargetBodySteamId, msg.TargetLimbIndex, msg.TargetItemInstanceId,
				msg.TargetTraderPosition is { } trader ? $"({trader.X}, {trader.Y})" : "none");
		}

		switch (msg.Kind)
		{
			case RemoteInventoryIntentKind.TransferToBody when msg.TargetSlotIndex < 0:
				_take.HandleRemoteBackpackTake(requester, owner, msg.ItemInstanceId);
				break;
			// Both manual directions ask the receiving body to confirm the exact release.
			case RemoteInventoryIntentKind.TransferToBody:
			case RemoteInventoryIntentKind.GiveToBody:
				return _placement.BeginGive(requester, msg, original);
			case RemoteInventoryIntentKind.ApplyToLimb:
				_itemUse.HandleRemoteHeldItemUse(requester, owner, msg.ItemInstanceId, msg.TargetLimbIndex, msg.Amount);
				break;
			case RemoteInventoryIntentKind.QuickTransferLiquid:
			case RemoteInventoryIntentKind.TransferLiquid:
				pairs.Ask(requester, msg);
				break;
			default:
				Forward(owner, msg);
				break;
		}

		return true;
	}

	private bool HandleCrossPlayer(ulong requester, RemoteInventoryIntentMsg msg, CharacterItemMsg source)
	{
		var children = msg.Kind == RemoteInventoryIntentKind.MoveContainerChildren;
		var target = children ? msg.TargetContainerInstanceId : msg.TargetItemInstanceId;
		if (target == 0 || target == msg.ItemInstanceId || msg.SlotSelection != 0 || msg.LimbSelection != 0
			|| msg.TargetTraderPosition is not null || (children ? msg.TargetItemInstanceId : msg.TargetContainerInstanceId) != 0
			|| (RemoteLiquidTransferPlan.IsPour(msg.Kind) ? !RemoteLiquidTransferPlan.ValidAmount(msg.Kind, msg.Amount) : msg.Amount != 0f)
			|| _characters.GetCharacterData(msg.TargetBodySteamId) is not { } destination
			|| !(children ? TryFindItem(destination.Items, target, out _) : pairs.CanAsk(msg, destination, source))
			|| !_arbitration.TryAdmit(requester, msg.ItemInstanceId, _time.NowMs, out _, target))
		{
			Refuse(msg, requester, "invalid or busy inventory pair.");
			return false;
		}

		if (children)
		{
			return _placement.BeginMoveChildren(requester, msg, source);
		}

		if (msg.Kind == RemoteInventoryIntentKind.UnloadBattery)
		{
			// The tool selects the action. Only the device changes and its owner runs native auto-pickup.
			Forward(msg.TargetBodySteamId, new RemoteInventoryIntentMsg
			{
				Kind = msg.Kind,
				OwnerSteamId = msg.TargetBodySteamId,
				ItemInstanceId = target,
			});
			return true;
		}

		pairs.Ask(requester, msg);
		return true;
	}

	/// <summary>The owner's own client replays the call. A remote owner receives the forwarded intent.</summary>
	private void Forward(ulong owner, RemoteInventoryIntentMsg msg)
	{
		if (owner == _session.LocalSteamId)
		{
			FireRemoteInventoryIntentReceived(msg);
			return;
		}

		_sender.Send(owner, NetMsg.RemoteInventoryIntent, msg);
	}

	/// <summary>The operands each intent kind needs, checked against the owner's own report and the requester identity.</summary>
	private bool TryValidateOperands(
		RemoteInventoryIntentMsg msg,
		CharacterDataMsg owner,
		CharacterItemMsg item,
		ulong requester,
		out string refusal)
	{
		switch (msg.Kind)
		{
			case RemoteInventoryIntentKind.DropItem:
			case RemoteInventoryIntentKind.DropWearable:
			case RemoteInventoryIntentKind.TakeOutOfContainer:
				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.MoveIntoContainer:
			case RemoteInventoryIntentKind.MoveContainerChildren:
				// The operand contract is the same for both: the item is the moved
				// item for the first kind and the SOURCE container for the second, and
				// neither may name itself as the destination.
				if (msg.TargetContainerInstanceId == 0 || msg.TargetContainerInstanceId == msg.ItemInstanceId)
				{
					refusal = $"invalid target container {msg.TargetContainerInstanceId}.";
					return false;
				}

				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.Drain:
				// The amount is the drain tick's operand. A non-finite value would
				// poison the owner's liquid stacks through the native call, and a
				// negative one would add liquid; a large finite amount is no more than
				// the gesture can legitimately do over time, so it is not bounded here.
				if (float.IsNaN(msg.Amount) || float.IsInfinity(msg.Amount) || msg.Amount < 0f)
				{
					refusal = $"unusable drain amount {msg.Amount}.";
					return false;
				}

				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.PickUpToSlot:
			case RemoteInventoryIntentKind.SwapSlots:
				var slotCount = owner.SlotCount > 0 ? owner.SlotCount : 3;
				if (msg.TargetSlotIndex < 0 || msg.TargetSlotIndex >= slotCount || msg.TargetBodySteamId != 0
					|| msg.TargetItemInstanceId != 0 || msg.TargetContainerInstanceId != 0)
				{
					refusal = $"target slot {msg.TargetSlotIndex} is outside the {slotCount}-slot inventory of the owner.";
					return false;
				}

				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.TransferToBody:
				// The host is the only role holding both peer identities: a
				// destination body that is neither the owner nor the requester
				// (a remote-to-remote handoff) is refused here, observably.
				if (msg.TargetBodySteamId != requester)
				{
					refusal = $"destination body {msg.TargetBodySteamId} is neither the owner nor the requester {requester}.";
					return false;
				}

				if (msg.TargetSlotIndex < -1 || msg.TargetContainerInstanceId != 0)
				{
					refusal = $"invalid destination slot {msg.TargetSlotIndex}.";
					return false;
				}

				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.GiveToBody:
				// The destination shape was checked before looking up the source. The receiver decides fit.
				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.ApplyToLimb:
				// -1 is legal AT THIS LAYER — the release names no limb when the wound view is
				// not readable — and whether it may be SERVED is the host chain's decision: the
				// families whose limb IS the action refuse it there (decision 246), while the
				// injection chain's -1 stays a legal auto-select.
				if (msg.TargetLimbIndex < -1)
				{
					refusal = $"invalid target limb {msg.TargetLimbIndex}.";
					return false;
				}

				// The landed held-remote-item flow covers carried slot items; a
				// worn item keeps the scope it had before this rework.
				if (item.SlotIndex < 0)
				{
					refusal = $"item {msg.ItemInstanceId} is worn (slot {item.SlotIndex}) — the held-item flow covers carried slot items only.";
					return false;
				}

				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.UseItem:
			case RemoteInventoryIntentKind.WearItem:
			case RemoteInventoryIntentKind.UnloadBattery:
				// One item operand, and the ownership fact above already named it: the
				// native call reads nothing else the host could check.
				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.QuickTransferLiquid:
			case RemoteInventoryIntentKind.TransferLiquid:
				if (!RemoteLiquidTransferPlan.ValidAmount(msg.Kind, msg.Amount) || msg.SourceLiquids.Count != 0 || msg.TargetLiquids.Count != 0
					|| msg.TargetBodySteamId != 0 || msg.TargetContainerInstanceId != 0 || msg.SlotSelection != 0
					|| msg.LimbSelection != 0 || msg.TargetTraderPosition is not null)
				{
					refusal = "invalid liquid transfer operands.";
					return false;
				}

				goto case RemoteInventoryIntentKind.CombineItems;
			case RemoteInventoryIntentKind.CombineItems:
			case RemoteInventoryIntentKind.LoadBattery:
				// The two-item kinds name a second item, and it must be one of the
				// OWNER's own items — the same ownership fact, checked for the second
				// operand. What the native guard then makes of the pair (combineable,
				// a slot that takes that battery) is the owner's business.
				if (msg.TargetItemInstanceId == 0 || msg.TargetItemInstanceId == msg.ItemInstanceId)
				{
					refusal = $"invalid target item {msg.TargetItemInstanceId}.";
					return false;
				}

				if (!pairs.TryReadOperand(msg.OwnerSteamId, owner, msg.TargetItemInstanceId, out var second))
				{
					refusal = $"the owner has no item instance {msg.TargetItemInstanceId}.";
					return false;
				}

				if (msg.Kind == RemoteInventoryIntentKind.CombineItems && pairs.IsLiquidPair(item, second))
				{
					refusal = "liquid containers require a dedicated transfer intent.";
					return false;
				}

				refusal = string.Empty;
				return true;
			case RemoteInventoryIntentKind.GiveToTrader:
				// The trader is an operand because the owner has no trader open: a
				// missing or unusable position would make the owner resolve a trader
				// that is not the one the requester pointed at, so it is refused here.
				if (msg.TargetTraderPosition is not { } trader)
				{
					refusal = "the trader hand-in carries no trader position.";
					return false;
				}

				if (float.IsNaN(trader.X) || float.IsInfinity(trader.X)
					|| float.IsNaN(trader.Y) || float.IsInfinity(trader.Y))
				{
					refusal = $"unusable trader position ({trader.X}, {trader.Y}).";
					return false;
				}

				refusal = string.Empty;
				return true;
			default:
				refusal = $"unknown intent kind {msg.Kind}.";
				return false;
		}
	}

	/// <summary>
	/// Host only: a ground item's hand-over reaches the player who is meant to receive it, as a <c>PickUpToSlot</c> aimed at the slot the giver
	/// released over. That client already holds a synced copy of the world item, so it runs the game's own pickup — the native guards, the pickup's
	/// sound and its puff — and its pickup report is what moves the custody row out of the world. Nothing is materialized here and no slot inside the
	/// giver's body is invented.
	/// </summary>
	private void ForwardWorldPickupToDestination(RemoteInventoryIntentMsg msg)
	{
		var destination = msg.TargetBodySteamId;
		var pickup = new RemoteInventoryIntentMsg
		{
			Kind = RemoteInventoryIntentKind.PickUpToSlot,
			OwnerSteamId = destination,
			ItemInstanceId = msg.ItemInstanceId,
			TargetSlotIndex = msg.TargetSlotIndex,
			TargetContainerInstanceId = msg.TargetContainerInstanceId,
			TargetItemInstanceId = msg.TargetItemInstanceId,
			TargetBodySteamId = destination,
		};

		// The host IS the receiver: `Forward` fires the applier on this machine instead of the wire.
		Forward(destination, pickup);
		_log.LogInformation("[RemoteIntent] ground hand-over: sent PickUpToSlot for item {Item} to {Destination} (slot {Slot}) — the receiver picks the world item up itself.",
			msg.ItemInstanceId, destination, msg.TargetSlotIndex);
	}

	internal static bool TryFindItem(List<CharacterItemMsg> items, ulong instanceId, out CharacterItemMsg found)
	{
		foreach (var item in items)
		{
			if (item.InstanceId == instanceId)
			{
				found = item;
				return true;
			}

			if (TryFindItem(item.Contents, instanceId, out found))
			{
				return true;
			}
		}

		found = null!;
		return false;
	}
}
