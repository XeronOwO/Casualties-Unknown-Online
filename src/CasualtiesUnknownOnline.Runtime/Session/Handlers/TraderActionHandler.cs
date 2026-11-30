using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// Routes guest sale requests and locally executed trader action reports
/// to the host's trade coordinator.
/// </summary>
[PacketHandler(NetMsg.TraderAction, NetMessageDirection.GuestToHost)]
public sealed class TraderActionHandler(ILogger<TraderActionHandler> log)
	: PacketHandlerBase<TraderActionMsg, IWorldHandlerContext>
{
	private readonly ILogger<TraderActionHandler> _log = log;

	protected override void Handle(ulong sender, TraderActionMsg msg, IWorldHandlerContext ctx)
	{
		ctx.World.FireTraderActionReceived(sender, msg);
		_log.LogInformation("[Trade] action received from={Sender} action={Action} trader=({X:0.0},{Y:0.0}).",
			sender, msg.Action, msg.Position.X, msg.Position.Y);
	}
}
