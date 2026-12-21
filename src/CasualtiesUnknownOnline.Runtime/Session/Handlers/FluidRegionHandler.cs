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
/// Sample the two streams independently. Moving rectangles must not restart the log
/// window every time the camera moves. Every region remains available at Debug.
/// </summary>
[PacketHandler(NetMsg.FluidRegion, NetMessageDirection.HostToGuest)]
public sealed class FluidRegionHandler(ILogger<FluidRegionHandler> log) : PacketHandlerBase<FluidRegionMsg, IWorldHandlerContext>
{
	private readonly ILogger<FluidRegionHandler> _log = log;

	/// <summary>Per-rectangle window for the receive log (see the class note).</summary>
	private readonly StreamLogWindow<ulong> _regions = new();
	private readonly StreamLogWindow<ulong> _full = new();

	protected override void Handle(ulong sender, FluidRegionMsg msg, IWorldHandlerContext ctx)
	{
		ctx.World.FireFluidRegionReceived(msg);
		var window = msg.FullViewport ? _full : _regions;
		if (window.TryLog(sender, Environment.TickCount, out var suppressed))
		{
			_log.LogInformation(
				"[Fluid] region=(x={X},y={Y},w={W},h={H}) cells={Cells} seq={Seq} from {Sender} full={Full} ({Suppressed} updates since last sample).",
				msg.OriginX, msg.OriginY, msg.Width, msg.Height, msg.Cells.Length, msg.Seq, sender, msg.FullViewport, suppressed);
			return;
		}

		_log.LogDebug("[Fluid] region=(x={X},y={Y},w={W},h={H}) cells={Cells} seq={Seq} from {Sender}.",
			msg.OriginX, msg.OriginY, msg.Width, msg.Height, msg.Cells.Length, msg.Seq, sender);
	}
}
