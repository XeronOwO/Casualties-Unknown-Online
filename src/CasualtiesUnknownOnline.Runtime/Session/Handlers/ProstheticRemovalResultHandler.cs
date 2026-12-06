using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.ProstheticRemovalResult, NetMessageDirection.GuestToHost)]
internal sealed class ProstheticRemovalResultHandler : PacketHandlerBase<ProstheticRemovalResultMsg, IPlayerInteractionHandlerContext>
{
	protected override void Handle(ulong sender, ProstheticRemovalResultMsg msg, IPlayerInteractionHandlerContext ctx) =>
		ctx.PlayerInteraction.MedicalOperations.HandleProstheticResult(sender, msg);
}
