using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// Live player presentation color update. This is a cosmetic rail: a guest's
/// own color change is reported to the host, stored in the roster presence and
/// relayed to the other guests; a host color change is broadcast directly.
/// Unlike handshake/join colors, this path keeps an already-running session's
/// name tags in sync without a reconnect.
/// </summary>
[PacketHandler(NetMsg.PlayerColorUpdate, NetMessageDirection.Bidirectional)]
public sealed class PlayerColorUpdateHandler(ILogger<PlayerColorUpdateHandler> log) : PacketHandlerBase<PlayerColorUpdateMsg, ISessionHandlerContext>
{
	private readonly ILogger<PlayerColorUpdateHandler> _log = log;

	protected override void Handle(ulong sender, PlayerColorUpdateMsg msg, ISessionHandlerContext ctx)
	{
		var session = ctx.Session;
		var memberId = msg.SteamId == 0 ? sender : msg.SteamId;
		var color = msg.HasColor ? msg.Color.ToNetColorRgba() : (NetColorRgba?)null;

		if (session.Role == SessionRole.Host)
		{
			if (memberId != sender)
			{
				_log.LogWarning("Player color update from {Sender} ignored: it names another member {Member}.", sender, memberId);
				return;
			}

			if (!session.TryGetMember(sender, out var guest) || !guest.Handshaken)
			{
				return;
			}

			guest.SelectedColor = color;
			session.BroadcastExcept(sender, NetMsg.PlayerColorUpdate, new PlayerColorUpdateMsg
			{
				SteamId = sender,
				HasColor = msg.HasColor,
				Color = msg.Color,
			});
			_log.LogInformation("Player color updated for {Member} (selected: {Selected}).", sender, msg.HasColor);
			return;
		}

		// The host relays the original owner's ID. A late colour cannot recreate a departed member.
		if (session.Role == SessionRole.Guest && sender == session.HostSteamId && memberId != session.LocalSteamId
			&& session.TryGetMember(memberId, out var member))
		{
			member.SelectedColor = color;
			_log.LogInformation("Player color updated for {Member} (selected: {Selected}).", memberId, msg.HasColor);
		}
	}
}
