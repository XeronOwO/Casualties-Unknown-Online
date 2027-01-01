using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// Ordinary messages and declared packets retain their delivery contracts.
/// The mod lifecycle also routes directed cosmetic values between admitted members.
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
