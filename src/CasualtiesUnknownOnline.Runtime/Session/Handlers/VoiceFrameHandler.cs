using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Voice;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.VoiceFrame, NetMessageDirection.Bidirectional)]
public sealed class VoiceFrameHandler(VoiceChannel voice) : PacketHandlerBase<VoiceFrameMsg, ISessionHandlerContext>
{
	protected override void Handle(ulong sender, VoiceFrameMsg msg, ISessionHandlerContext ctx) =>
		voice.Receive(sender, msg);
}
