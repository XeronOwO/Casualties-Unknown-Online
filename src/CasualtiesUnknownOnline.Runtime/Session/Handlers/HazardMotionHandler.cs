using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.HazardMotion, NetMessageDirection.HostToGuest)]
internal sealed class HazardMotionHandler : PacketHandlerBase<HazardMotionMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, HazardMotionMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Hazards.FireHazardMotionReceived(msg);
}
