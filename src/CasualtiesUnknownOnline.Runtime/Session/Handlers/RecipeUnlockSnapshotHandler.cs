using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

[PacketHandler(NetMsg.RecipeUnlockSnapshot, NetMessageDirection.Bidirectional)]
public sealed class RecipeUnlockSnapshotHandler(ILogger<RecipeUnlockSnapshotHandler> log) : PacketHandlerBase<RecipeUnlockSnapshotMsg, ICraftHandlerContext>
{
	private readonly ILogger<RecipeUnlockSnapshotHandler> _log = log;

	protected override void Handle(ulong sender, RecipeUnlockSnapshotMsg msg, ICraftHandlerContext ctx)
	{
		ctx.Craft.FireRecipeUnlockSnapshotReceived(sender, msg);
		_log.LogDebug("[Crafting] Recipe report received from {Sender} for run {Epoch}.", sender, msg.RunEpoch);
	}
}
