using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Remembers one outcome per buyer and purchase for the life of the session.</summary>
internal sealed class TradePurchaseReceipts
{
	internal readonly record struct Delivery(ulong ItemId, bool RewardBuyer);

	private readonly Dictionary<(ulong Buyer, Guid PurchaseId), Delivery?> _purchases = [];

	internal (bool FirstReport, TraderStateMsg Receipt)? Resolve(ulong buyer, TraderActionMsg report, Func<TraderItemMsg, Delivery?> buyOffer)
	{
		if (report.PurchaseId == Guid.Empty)
		{
			return null;
		}

		var key = (buyer, report.PurchaseId);
		var firstReport = !_purchases.TryGetValue(key, out var delivery);
		if (firstReport)
		{
			delivery = report.PurchaseOffer is { } offer && offer.Id == report.ItemId ? buyOffer(offer) : null;
			_purchases.Add(key, delivery);
		}

		return (firstReport, new TraderStateMsg
		{
			PurchaseId = report.PurchaseId,
			RejectedAction = delivery is null ? (byte)TraderActionKind.Purchase : (byte)0,
			PurchasedItemId = delivery?.ItemId ?? 0,
			RewardBuyer = delivery?.RewardBuyer ?? false,
		});
	}

	internal void Clear() => _purchases.Clear();
}
