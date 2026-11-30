using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>Remembers one outcome per buyer and purchase for the life of the session.</summary>
internal sealed class TradePurchaseReceipts
{
	private readonly Dictionary<(ulong Buyer, Guid PurchaseId), bool> _acceptedPurchases = [];

	internal (bool FirstReport, TraderStateMsg Receipt)? Resolve(ulong buyer, TraderActionMsg report, Func<TraderItemMsg, bool> buyOffer)
	{
		if (report.PurchaseId == Guid.Empty)
		{
			return null;
		}

		var key = (buyer, report.PurchaseId);
		var firstReport = !_acceptedPurchases.TryGetValue(key, out var accepted);
		if (firstReport)
		{
			accepted = report.PurchaseOffer is { } offer && offer.Id == report.ItemId && buyOffer(offer);
			_acceptedPurchases.Add(key, accepted);
		}

		return (firstReport, new TraderStateMsg
		{
			PurchaseId = report.PurchaseId,
			RejectedAction = accepted ? (byte)0 : (byte)TraderActionKind.Purchase,
		});
	}

	internal void Clear() => _acceptedPurchases.Clear();
}
