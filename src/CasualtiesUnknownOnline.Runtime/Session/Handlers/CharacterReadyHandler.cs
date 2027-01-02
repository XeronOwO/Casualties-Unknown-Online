using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.CharacterReady, NetMessageDirection.GuestToHost)]
internal sealed class CharacterReadyHandler : PacketHandlerBase<CharacterReadyMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, CharacterReadyMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Readiness.Receive(sender, msg);
}
