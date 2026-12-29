using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Steam;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>Host → guest: handshake completion. Upserts the host member (a repeated
/// ack must not rebuild the entity — that would reset the interpolation buffer).
/// Answers with the AckAck leg (HandshakeAckAckMsg): the host only counts the
/// member as handshaken once it receives it (HandshakeAckAckHandler).</summary>
[PacketHandler(NetMsg.HandshakeAck, NetMessageDirection.HostToGuest)]
public sealed class HandshakeAckHandler(PacketSender sender, ILogger<HandshakeAckHandler> log) : PacketHandlerBase<HandshakeAckMsg, ISessionHandlerContext>
{
	private readonly PacketSender _sender = sender;
	private readonly ILogger<HandshakeAckHandler> _log = log;

	protected override void Handle(ulong sender, HandshakeAckMsg msg, ISessionHandlerContext ctx)
	{
		var session = ctx.Session;
		var protocol = msg.Protocol;
		var hostState = (SceneStateType)msg.Scene.State;
		if (protocol != ProtocolVersion.Current)
		{
			_log.LogWarning("Host {Host} speaks protocol {HostProtocol}; we speak {Current}. Ending session.",
				sender, protocol, ProtocolVersion.Current);
			session.EndSession();
			return;
		}

		var member = session.GetOrCreateMember(sender);
		var wasHandshaken = member.Handshaken;
		var wasInWorld = member.InWorld;
		member.InWorld = hostState == SceneStateType.InWorld;
		member.Handshaken = true;
		member.VoiceLink = msg.VoiceLink;
		member.DisplayName = IpDisplayNamePolicy.Normalize(msg.DisplayName);
		member.SelectedColor = msg.HasColor ? msg.Color.ToNetColorRgba() : (NetColorRgba?)null;

		// Edge only: the host re-sends this ack while its member stays unconfirmed
		// (SessionPeerMaintenance), and a repeat must not re-fire every readiness
		// subscriber (ModLifecycle's PlayerJoined, the item domain's watermark grant) —
		// the exact rule the host's own ack-ack handler documents. The scene event is
		// edge-gated too: a repeat whose scene field says the same thing must not
		// re-drive the adapter's entry/exit handlers.
		if (!wasHandshaken)
		{
			session.FireMemberAdded(sender); // the handshake completed — domains keyed on member readiness hook here
		}

		var wasActive = session.SessionActive;
		session.SessionActive = true;
		if (!wasActive)
		{
			_log.LogInformation("Handshake complete with host {Host}.", sender);
			session.FireSessionActivated();
		}

		// The ack carries the host's scene state — surface it like a regular
		// scene change so a reconnecting guest follows the host into a world
		// that is already running (Game Adapter auto-starts the run). Fired on the
		// value's edge: a re-sent ack must not re-run the entry/exit handlers.
		if (!wasHandshaken || wasInWorld != member.InWorld)
		{
			session.FireRemoteSceneChanged(sender, hostState == SceneStateType.InWorld);
		}

		// Third leg of the handshake: the host marks us Handshaken only on this
		// arrival — the start gate's wait list then holds only members whose
		// connection actually completed (a lost ack keeps a guest retrying
		// forever; without this leg the host would wait 30 s at its gate for a
		// member that is not even loading).
		_sender.Send(sender, NetMsg.HandshakeAckAck, new HandshakeAckAckMsg());
	}
}
