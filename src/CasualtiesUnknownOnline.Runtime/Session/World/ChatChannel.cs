using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Chat;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

/// <summary>
/// The text-chat channel: guest → host reports and the host's fan-out to the
/// other members. The host is the only relay — a guest never sends a chat line
/// directly to another guest. Public and private lines use distinct messages.
/// </summary>
public sealed class ChatChannel(ISessionControl session, PacketSender sender)
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;

	/// <summary>The guest sends to the host; the host can also chat in a solo session.</summary>
	internal bool TrySendChat(ChatMsg msg, out int failedRecipients)
	{
		failedRecipients = 0;
		if (!_session.SessionActive || msg.SenderSteamId != _session.LocalSteamId || !ChatPolicy.IsValid(msg.Text))
		{
			return false;
		}

		if (_session.Role == SessionRole.Guest)
		{
			return _sender.TrySend(_session.HostSteamId, NetMsg.Chat, msg);
		}

		if (_session.Role != SessionRole.Host)
		{
			return false;
		}

		var (accepted, failed) = BroadcastChat(msg);
		failedRecipients = failed;
		return accepted > 0 || failed == 0;
	}

	/// <summary>Host only: fan a chat line out to every member except the author.</summary>
	internal (int Accepted, int Failed) BroadcastChat(ChatMsg msg) =>
		_sender.SendToAll(_session.Members.Where(m => m.Handshaken && m.SteamId != _session.LocalSteamId).Select(m => m.SteamId),
			NetMsg.Chat, msg, excludeSteamId: msg.SenderSteamId);

	/// <summary>A chat line arrived: a guest report on the host, a relay on the guests.</summary>
	public event Action<ulong, ChatMsg>? ChatReceived;

	public void FireChatReceived(ulong sender, ChatMsg msg) => ChatReceived?.Invoke(sender, msg);

	public bool SendPrivateChat(PrivateChatMsg msg)
	{
		if (!_session.SessionActive || _session.Role is not (SessionRole.Guest or SessionRole.Host)
			|| msg.Rejected || msg.SenderSteamId != _session.LocalSteamId || !ChatPolicy.IsPeer(_session, msg.RecipientSteamId)
			|| !ChatPolicy.IsValid(msg.Text))
		{
			return false;
		}

		var host = _session.Role == SessionRole.Host;
		if (!_sender.TrySend(host ? msg.RecipientSteamId : _session.HostSteamId, NetMsg.PrivateChat, msg))
		{
			return false;
		}

		if (host)
		{
			FirePrivateChatReceived(msg);
		}

		return true;
	}

	public event Action<PrivateChatMsg>? PrivateChatReceived;

	public void FirePrivateChatReceived(PrivateChatMsg msg) => PrivateChatReceived?.Invoke(msg);
}
