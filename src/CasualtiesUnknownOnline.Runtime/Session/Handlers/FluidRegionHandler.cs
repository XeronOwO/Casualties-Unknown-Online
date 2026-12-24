using System;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// The host's fluid-grid region arrived (unreliable state stream): apply it
/// onto the local grid (the game's own renderer then draws it). The host is
/// the fluid authority — the guest never simulates, it renders the streamed
/// regions; every region is an absolute RLE snapshot of its rectangle, so an
/// apply is idempotent and a lost message is healed by the next one.
///
/// A receiver sees an absolute rectangle. Only the sender knows whether it was a scheduled
/// recovery or a diff covering the same area. Bound the log per sender even while moving.
/// </summary>
[PacketHandler(NetMsg.FluidRegion, NetMessageDirection.HostToGuest)]
public sealed class FluidRegionHandler(ILogger<FluidRegionHandler> log) : PacketHandlerBase<FluidRegionMsg, IWorldHandlerContext>
{
	private readonly ILogger<FluidRegionHandler> _log = log;

	/// <summary>Per-sender window for the receive log (see the class note).</summary>
	private readonly StreamLogWindow<ulong> _regions = new();

	protected override void Handle(ulong sender, FluidRegionMsg msg, IWorldHandlerContext ctx)
	{
		ctx.World.FireFluidRegionReceived(msg);
		if (_regions.TryLog(sender, Environment.TickCount, out var suppressed))
		{
			_log.LogInformation(
				"[Fluid] region=(x={X},y={Y},w={W},h={H}) cells={Cells} seq={Seq} from {Sender} ({Suppressed} updates since last sample).",
				msg.OriginX, msg.OriginY, msg.Width, msg.Height, msg.Cells.Length, msg.Seq, sender, suppressed);
			return;
		}

		_log.LogDebug("[Fluid] region=(x={X},y={Y},w={W},h={H}) cells={Cells} seq={Seq} from {Sender}.",
			msg.OriginX, msg.OriginY, msg.Width, msg.Height, msg.Cells.Length, msg.Seq, sender);
	}
}
