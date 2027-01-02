using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.FanMotion, NetMessageDirection.HostToGuest)]
internal sealed class FanMotionHandler : PacketHandlerBase<FanMotionMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, FanMotionMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Hazards.FireFanMotionReceived(msg);
}
