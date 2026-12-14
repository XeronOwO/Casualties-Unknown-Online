using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// Only a live guest can report consumption. The grid owner decides whether
/// the report actually changed the world and warrants a relay.
/// </summary>
[PacketHandler(NetMsg.FluidInteraction, NetMessageDirection.Bidirectional)]
public sealed class FluidInteractionHandler(ILogger<FluidInteractionHandler> log) : PacketHandlerBase<FluidInteractionMsg, IWorldSessionHandlerContext>
{
	private readonly ILogger<FluidInteractionHandler> _log = log;

	protected override void Handle(ulong sender, FluidInteractionMsg msg, IWorldSessionHandlerContext ctx)
	{
		if (msg.Kind != FluidInteractionMsg.KindDrink || msg.Liquid == 0 || msg.X < 0 || msg.Y < 0)
		{
			return;
		}

		var session = ctx.Session;
		if (session.Role == SessionRole.Host)
		{
			if (!session.TryGetMember(sender, out var member) || !member.Handshaken || !member.InWorld)
			{
				return;
			}
		}
		else if (session.Role != SessionRole.Guest || sender != session.HostSteamId)
		{
			return;
		}

		_log.LogDebug("[Fluid] drink at=({X},{Y}) liquid={Liquid} from {Sender}.", msg.X, msg.Y, msg.Liquid, sender);
		ctx.World.FireFluidInteractionReceived(sender, msg);
	}
}
