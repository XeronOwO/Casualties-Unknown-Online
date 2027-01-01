using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.CommandFeedback, NetMessageDirection.HostToGuest)]
internal sealed class CommandFeedbackHandler(CommandRelayHub relay)
	: PacketHandlerBase<CommandFeedbackMsg, IWorldSessionHandlerContext>
{
	protected override void Handle(ulong sender, CommandFeedbackMsg msg, IWorldSessionHandlerContext ctx) =>
		relay.Feedback.Deliver(sender, msg);
}
