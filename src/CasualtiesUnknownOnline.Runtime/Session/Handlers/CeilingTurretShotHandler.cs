using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.CeilingTurretShot, NetMessageDirection.HostToGuest)]
internal sealed class CeilingTurretShotHandler : PacketHandlerBase<CeilingTurretShotMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, CeilingTurretShotMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Hazards.FireCeilingTurretShotReceived(msg);
}
