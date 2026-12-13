using System;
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

	/// <summary>Guest: report a locally-authored chat line to the host.</summary>
	public void SendChat(ChatMsg msg)
	{
		if (!_session.SessionActive || _session.Role != SessionRole.Guest)
		{
			return;
		}

		_sender.Send(_session.HostSteamId, NetMsg.Chat, msg);
	}

	/// <summary>Host only: fan a chat line out to every member except the author.</summary>
	public void BroadcastChat(ulong excludeSteamId, ChatMsg msg)
	{
		if (_session.Role != SessionRole.Host || !_session.SessionActive)
		{
			return;
		}

		_session.BroadcastExcept(excludeSteamId, NetMsg.Chat, msg);
	}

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
