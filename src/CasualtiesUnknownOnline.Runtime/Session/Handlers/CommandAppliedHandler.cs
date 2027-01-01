using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.CommandApplied, NetMessageDirection.GuestToHost)]
internal sealed class CommandAppliedHandler(CommandReceipts receipts) : PacketHandlerBase<CommandAppliedMsg, IWorldSessionHandlerContext>
{
	protected override void Handle(ulong sender, CommandAppliedMsg msg, IWorldSessionHandlerContext ctx) =>
		receipts.Accept(sender, msg, ctx.World.CurrentGeneration);
}
