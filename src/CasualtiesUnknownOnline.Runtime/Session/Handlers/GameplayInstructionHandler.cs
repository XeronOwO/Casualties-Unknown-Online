using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Commands;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.GameplayInstruction, NetMessageDirection.HostToGuest)]
internal sealed class GameplayInstructionHandler(ILogger<GameplayInstructionHandler> log, INativeGameplay? game = null)
	: PacketHandlerBase<GameplayInstructionMsg, IWorldSessionHandlerContext>
{
	protected override void Handle(ulong sender, GameplayInstructionMsg msg, IWorldSessionHandlerContext ctx)
	{
		if (ctx.Session is not { Role: SessionRole.Guest, SessionActive: true, LocalInWorld: true }
			|| sender != ctx.Session.HostSteamId || msg.Issuer == 0
			|| (msg.Issuer != sender && msg.Issuer != ctx.Session.LocalSteamId
				&& (!ctx.Session.TryGetMember(msg.Issuer, out var issuer) || !issuer.Handshaken || !issuer.InWorld))
			|| !NativeGameplayPolicy.ValidInstruction(msg.Name, msg.Arguments)
			|| ctx.World.CurrentGeneration is not { } current || msg.Generation is not { } stamp
			|| stamp.RunEpoch != current.RunEpoch || stamp.LayerIndex != current.LayerIndex)
		{
			return;
		}

		var applied = game?.TryApply(msg.Name, msg.Arguments) == true;
		if (msg.ReceiptId != 0)
		{
			ctx.Session.SendTo(sender, NetMsg.CommandApplied, new CommandAppliedMsg { ReceiptId = msg.ReceiptId, Applied = applied });
		}

		if (!applied)
		{
			log.LogWarning("Could not apply {Action} on this client in layer {Layer}.", msg.Name, current.LayerIndex);
		}
	}
}
