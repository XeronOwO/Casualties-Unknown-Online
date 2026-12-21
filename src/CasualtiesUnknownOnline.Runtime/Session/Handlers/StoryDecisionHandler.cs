using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.StoryDecision, NetMessageDirection.HostToGuest)]
internal sealed class StoryDecisionHandler : PacketHandlerBase<StoryDecisionMsg, IWorldHandlerContext>
{
	protected override void Handle(ulong sender, StoryDecisionMsg msg, IWorldHandlerContext ctx) =>
		ctx.World.Story.Receive(sender, msg);
}
