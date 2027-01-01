using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>One host decision per actor and request. Retries never reapply stock or personal effects.</summary>
internal sealed class TradeReceipts
{
	internal readonly record struct Delivery(ulong ItemId, bool RewardBuyer);

	private readonly Dictionary<(ulong Actor, Guid RequestId), TraderStateMsg> _answers = [];

	internal static bool RequiresReceipt(TraderActionKind action) =>
		action is TraderActionKind.Purchase or TraderActionKind.PurchaseDeclined or TraderActionKind.Haggle
			or TraderActionKind.Hug or TraderActionKind.MoveTo;

	internal (bool FirstReport, TraderStateMsg Receipt)? Resolve(ulong actor, TraderActionMsg report,
		Func<TraderItemMsg, Delivery?> buyOffer, Func<TraderReaction> interact)
	{
		if (report.RequestId == Guid.Empty || !RequiresReceipt(report.Action))
		{
			return null;
		}

		var key = (actor, report.RequestId);
		if (_answers.TryGetValue(key, out var existing))
		{
			return (false, existing);
		}

		var receipt = new TraderStateMsg { RequestId = report.RequestId };
		if (report.Action is TraderActionKind.Purchase or TraderActionKind.PurchaseDeclined)
		{
			if (report.PurchaseOffer is { } offer && offer.Id == report.ItemId && buyOffer(offer) is { } delivery)
			{
				receipt.PurchasedItemId = delivery.ItemId;
				receipt.RewardBuyer = delivery.RewardBuyer;
			}
			else
			{
				receipt.RejectedAction = (byte)TraderActionKind.Purchase;
			}
		}
		else
		{
			receipt.Reaction = interact();
			if (receipt.Reaction == TraderReaction.None)
			{
				receipt.RejectedAction = (byte)report.Action;
			}
		}

		_answers.Add(key, receipt);
		return (true, receipt);
	}

	internal void Clear() => _answers.Clear();
}
