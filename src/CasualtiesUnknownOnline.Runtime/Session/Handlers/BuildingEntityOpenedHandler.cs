using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// Only a confirmed open is relayed. The opener already ran the native drop routine.
/// </summary>
[PacketHandler(NetMsg.BuildingEntityOpened, NetMessageDirection.Bidirectional)]
public sealed class BuildingEntityOpenedHandler(ILogger<BuildingEntityOpenedHandler> log)
	: PacketHandlerBase<BuildingEntityOpenedMsg, IWorldSessionHandlerContext>
{
	private readonly ILogger<BuildingEntityOpenedHandler> _log = log;

	protected override void Handle(ulong sender, BuildingEntityOpenedMsg msg, IWorldSessionHandlerContext ctx)
	{
		if (!ctx.World.FireBuildingEntityOpenedReceived(sender, msg))
		{
			return;
		}

		if (ctx.Session.Role == SessionRole.Host)
		{
			ctx.Session.BroadcastExcept(sender, NetMsg.BuildingEntityOpened, new BuildingEntityOpenedMsg { Target = msg.Target, Generation = msg.Generation });
		}

		_log.LogInformation("Building {Prefab} opened by {Sender}.", msg.Target!.PrefabId, sender);
	}
}
