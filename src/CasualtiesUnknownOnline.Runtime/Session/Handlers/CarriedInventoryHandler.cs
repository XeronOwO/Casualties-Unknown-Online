using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// A guest's carried inventory with self-assigned ids (its local generation
/// finished): the host registers the entries in the guest's transfer table —
/// the authoritative record that makes the guest's use/slot reports arbitrate
/// normally.
/// </summary>
[PacketHandler(NetMsg.CarriedInventory, NetMessageDirection.GuestToHost)]
public sealed class CarriedInventoryHandler(ILogger<CarriedInventoryHandler> log, IKernelCheckpointSource checkpoints) : PacketHandlerBase<CarriedInventoryMsg, IItemHandlerContext>
{
	private readonly ILogger<CarriedInventoryHandler> _log = log;

	protected override void Handle(ulong sender, CarriedInventoryMsg msg, IItemHandlerContext ctx)
	{
		if (msg.RunEpoch != checkpoints.CurrentRunEpoch.Value || msg.LayerIndex != (checkpoints.CurrentLayerIndex ?? 0))
		{
			return;
		}
		ctx.Items.FireCarriedInventoryReceived(sender, msg.Items, msg.IsBoundary);
		_log.LogInformation("Carried inventory of {Sender}: {Count} items.", sender, msg.Items.Count);
	}
}
