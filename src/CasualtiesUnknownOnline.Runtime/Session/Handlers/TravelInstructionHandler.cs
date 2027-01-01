using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.TravelInstruction, NetMessageDirection.HostToGuest)]
internal sealed class TravelInstructionHandler(ILogger<TravelInstructionHandler> log, ILocalTravel? travel = null)
	: PacketHandlerBase<TravelInstructionMsg, IWorldSessionHandlerContext>
{
	protected override void Handle(ulong sender, TravelInstructionMsg msg, IWorldSessionHandlerContext ctx)
	{
		if (ctx.Session is not { Role: SessionRole.Guest, SessionActive: true, LocalInWorld: true }
			|| sender != ctx.Session.HostSteamId || !msg.IsValid
			|| ctx.World.CurrentGeneration is not { } current || msg.Generation is not { } stamp
			|| stamp.RunEpoch != current.RunEpoch || stamp.LayerIndex != current.LayerIndex)
		{
			return;
		}

		var applied = travel?.Apply(msg) == true;
		if (msg.ReceiptId != 0)
		{
			ctx.Session.SendTo(sender, NetMsg.CommandApplied, new CommandAppliedMsg { ReceiptId = msg.ReceiptId, Applied = applied });
		}

		if (!applied)
		{
			log.LogWarning("Could not apply {Action} to the local body in layer {Layer}.", msg.Action, current.LayerIndex);
		}
	}
}
