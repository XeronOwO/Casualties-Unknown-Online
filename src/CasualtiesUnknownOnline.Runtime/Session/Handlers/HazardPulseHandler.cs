using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.HazardPulse, NetMessageDirection.Bidirectional)]
internal sealed class HazardPulseHandler : PacketHandlerBase<HazardPulseMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, HazardPulseMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Hazards.FireHazardPulseReceived(sender, msg);
}
