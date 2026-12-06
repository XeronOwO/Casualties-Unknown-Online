using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.ProstheticRemovalInstruction, NetMessageDirection.HostToGuest)]
internal sealed class ProstheticRemovalInstructionHandler : PacketHandlerBase<ProstheticRemovalInstructionMsg, IPlayerInteractionHandlerContext>
{
	protected override void Handle(ulong sender, ProstheticRemovalInstructionMsg msg, IPlayerInteractionHandlerContext ctx) =>
		ctx.PlayerInteraction.MedicalOperations.HandleProstheticInstruction(sender, msg);
}
