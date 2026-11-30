using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// A trader's authoritative state arrived (the host computed it — an
/// interaction, the world-entry snapshot, or the 5 s fallback) — the guest
/// applies the stock and trader fields. A buyer-only receipt completes the
/// purchase identified in that frame.
/// </summary>
[PacketHandler(NetMsg.TraderState, NetMessageDirection.HostToGuest)]
public sealed class TraderStateHandler(ILogger<TraderStateHandler> log)
	: PacketHandlerBase<TraderStateMsg, IWorldHandlerContext>
{
	private readonly ILogger<TraderStateHandler> _log = log;

	protected override void Handle(ulong sender, TraderStateMsg msg, IWorldHandlerContext ctx)
	{
		ctx.World.FireTraderStateReceived(msg);
		if (msg.PurchaseId != Guid.Empty)
		{
			_log.LogInformation("[Trade] purchase receipt {Purchase} accepted={Accepted}.", msg.PurchaseId, msg.RejectedAction == 0);
			return;
		}
		_log.LogInformation("[Trade] state received trader=({X:0.0},{Y:0.0}) rep={Rep} items={N} reject={Reject}.",
			msg.Position.X, msg.Position.Y, msg.Reputation, msg.Items.Length, msg.RejectedAction);
	}
}
