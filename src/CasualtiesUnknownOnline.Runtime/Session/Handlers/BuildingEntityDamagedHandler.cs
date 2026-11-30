using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Handlers;

/// <summary>
/// A player's attack damaged a building entity, star semantics (local compute
/// → report → arbitrate → fan-out): the host applies the damage to its own
/// copy — which is what rolls the host-side entity drops — and relays to the
/// other members (the source excluded, it already applied locally). Guest:
/// the host's broadcast — apply it.
/// </summary>
[PacketHandler(NetMsg.BuildingEntityDamaged, NetMessageDirection.Bidirectional)]
public sealed class BuildingEntityDamagedHandler(ILogger<BuildingEntityDamagedHandler> log)
	: PacketHandlerBase<BuildingEntityDamagedMsg, IWorldSessionHandlerContext>
{
	private readonly ILogger<BuildingEntityDamagedHandler> _log = log;

	protected override void Handle(ulong sender, BuildingEntityDamagedMsg msg, IWorldSessionHandlerContext ctx)
	{
		var host = ctx.Session.Role == SessionRole.Host;
		if (msg.Target is not null &&
			(ctx.World.CurrentGeneration is not { } current || msg.Generation is not { } reported
			|| current.RunEpoch != reported.RunEpoch || current.LayerIndex != reported.LayerIndex
			|| msg.Damage <= 0f || float.IsNaN(msg.Damage) || float.IsInfinity(msg.Damage)
			|| (!host && (msg.Health is not { } health || health < 0f || float.IsNaN(health) || float.IsInfinity(health)))))
		{
			return;
		}

		if (host)
		{
			msg.Health = null;
		}

		ctx.World.FireBuildingEntityDamagedReceived(msg);
		if (host && (msg.Target is null || msg.Health is not null))
		{
			ctx.Session.BroadcastExcept(sender, NetMsg.BuildingEntityDamaged, msg);
		}

		_log.LogInformation("Building entity damaged at {Pos} for {Damage} by {Sender}.", msg.Position, msg.Damage, sender);
	}
}
