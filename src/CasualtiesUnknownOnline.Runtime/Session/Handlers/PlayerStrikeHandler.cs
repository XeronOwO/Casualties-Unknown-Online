using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.PlayerStrike, NetMessageDirection.Bidirectional)]
public sealed class PlayerStrikeHandler(PlayerCombat combat) : PacketHandlerBase<PlayerStrikeMsg, ISessionHandlerContext>
{
	protected override void Handle(ulong sender, PlayerStrikeMsg msg, ISessionHandlerContext ctx) =>
		combat.Receive(sender, msg);
}
