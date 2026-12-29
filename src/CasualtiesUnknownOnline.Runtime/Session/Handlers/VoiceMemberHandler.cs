using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Voice;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.VoiceMember, NetMessageDirection.HostToGuest)]
internal sealed class VoiceMemberHandler(VoiceChannel voice) : PacketHandlerBase<VoiceMemberMsg, ISessionHandlerContext>
{
	protected override void Handle(ulong sender, VoiceMemberMsg msg, ISessionHandlerContext ctx) =>
		voice.Announce(sender, msg);
}
