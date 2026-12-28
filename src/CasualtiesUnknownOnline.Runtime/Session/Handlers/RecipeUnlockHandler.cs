using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.RecipeUnlock, NetMessageDirection.Bidirectional)]
public sealed class RecipeUnlockHandler(ILogger<RecipeUnlockHandler> log) : PacketHandlerBase<RecipeUnlockMsg, ICraftHandlerContext>
{
	private readonly ILogger<RecipeUnlockHandler> _log = log;

	protected override void Handle(ulong sender, RecipeUnlockMsg msg, ICraftHandlerContext ctx)
	{
		ctx.Craft.FireRecipeUnlockReceived(sender, msg);
		_log.LogDebug("[Crafting] Recipe report received from {Sender} for run {Epoch}.", sender, msg.RunEpoch);
	}
}
