using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Chat;
using CasualtiesUnknownOnline.Runtime.Session.World;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.PrivateChat, NetMessageDirection.Bidirectional)]
public sealed class PrivateChatHandler(PacketSender packets, ChatChannel channel) : PacketHandlerBase<PrivateChatMsg, ISessionHandlerContext>
{
	protected override void Handle(ulong sender, PrivateChatMsg msg, ISessionHandlerContext ctx)
	{
		var session = ctx.Session;
		var author = msg.SenderSteamId;
		var target = msg.RecipientSteamId;
		if (!session.SessionActive || author == 0 || target == 0 || author == target
			|| !ChatPolicy.IsPeer(session, sender) || (!msg.Rejected && !ChatPolicy.IsValid(msg.Text)))
		{
			return;
		}

		if (session.Role == SessionRole.Guest)
		{
			if (sender == session.HostSteamId && (author == session.LocalSteamId || (!msg.Rejected && target == session.LocalSteamId)))
			{
				channel.FirePrivateChatReceived(msg);
			}

			return;
		}

		if (session.Role != SessionRole.Host || sender != author || msg.Rejected)
		{
			return;
		}

		if (target == session.LocalSteamId)
		{
			channel.FirePrivateChatReceived(msg);
		}
		else if (!ChatPolicy.IsPeer(session, target) || !packets.TrySend(target, NetMsg.PrivateChat, msg))
		{
			packets.Send(author, NetMsg.PrivateChat, new PrivateChatMsg
			{
				SenderSteamId = author,
				RecipientSteamId = target,
				Rejected = true,
			});
			return;
		}

		// This echo acknowledges relay acceptance, not that the other player read the line.
		packets.Send(author, NetMsg.PrivateChat, msg);
	}
}
