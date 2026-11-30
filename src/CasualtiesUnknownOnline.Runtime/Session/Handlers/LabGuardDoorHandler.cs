using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.LabGuardDoor, NetMessageDirection.Bidirectional)]
internal sealed class LabGuardDoorHandler : PacketHandlerBase<LabGuardDoorMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, LabGuardDoorMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.FireLabGuardDoorReceived(sender, msg);
}
