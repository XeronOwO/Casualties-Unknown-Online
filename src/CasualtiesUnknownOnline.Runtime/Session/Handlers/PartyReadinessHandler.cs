using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.PartyReadiness, NetMessageDirection.HostToGuest)]
internal sealed class PartyReadinessHandler : PacketHandlerBase<PartyReadinessMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, PartyReadinessMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Readiness.Receive(sender, msg);
}
