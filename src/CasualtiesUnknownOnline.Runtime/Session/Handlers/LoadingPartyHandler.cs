using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.LoadingParty, NetMessageDirection.HostToGuest)]
internal sealed class LoadingPartyHandler : PacketHandlerBase<LoadingPartyMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, LoadingPartyMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.ReceiveLoadingParty(msg.Participants);
}
