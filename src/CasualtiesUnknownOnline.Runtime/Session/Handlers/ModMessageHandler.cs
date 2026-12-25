using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// A mod frame arrived (NetMsg.ModMessage — Phase 4 Mod API). No auto-relay:
/// the frame already carries the sender and the destination direction (a guest
/// sent it as a report to the host; the host sent it as a directed/broadcast
/// frame) — star topology, the frame is routed to the local mod with the
/// carried id, unknown ids are dropped with a log.
/// </summary>
[PacketHandler(NetMsg.ModMessage, NetMessageDirection.Bidirectional)]
public sealed class ModMessageHandler(ILogger<ModMessageHandler> log) : PacketHandlerBase<ModMessageMsg, IModHandlerContext>
{
	private readonly ILogger<ModMessageHandler> _log = log;

	protected override void Handle(ulong sender, ModMessageMsg msg, IModHandlerContext ctx)
	{
		ctx.Mods.FireModMessageReceived(sender, msg);
		// Streaming mods send several frames each second. The traffic monitor already aggregates bytes.
		if (_log.IsEnabled(LogLevel.Trace))
		{
			_log.LogTrace("[Mods] {Sender} → {ModId} ({Length} bytes).", sender, msg.ModId, msg.Payload?.Length ?? 0);
		}
	}
}
