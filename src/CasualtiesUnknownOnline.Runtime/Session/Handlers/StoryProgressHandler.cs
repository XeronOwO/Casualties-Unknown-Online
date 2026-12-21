using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.StoryProgress, NetMessageDirection.GuestToHost)]
internal sealed class StoryProgressHandler : PacketHandlerBase<StoryProgressMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, StoryProgressMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Story.Receive(sender, msg);
}
