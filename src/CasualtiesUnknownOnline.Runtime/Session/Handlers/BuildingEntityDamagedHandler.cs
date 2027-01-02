using CasualtiesUnknownOnline.Application.Kernel;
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
		var identified = msg.Target is not null || msg.EnemyId is not null;
		if (msg.EnemyId is { } enemy && (enemy.Epoch == 0 || msg.Target is not null || msg.Contact != SawContact.None))
		{
			return;
		}
		if (msg.Contact != SawContact.None &&
			(msg.Target?.PrefabId != "sawblade" || msg.PlayHitSound || msg.PlayHitFlash
			|| (msg.Contact != SawContact.Body && (host || msg.Contact != SawContact.World))))
		{
			return;
		}
		if (ctx.World.CurrentGeneration is not { } current || msg.Generation is not { } reported
			|| current.RunEpoch != reported.RunEpoch || current.LayerIndex != reported.LayerIndex
			|| !float.IsFinite(msg.Position.X) || !float.IsFinite(msg.Position.Y)
			|| msg.Damage <= 0f || !float.IsFinite(msg.Damage)
			|| (msg.Target is { } target && !KernelDomainWireMapper.FromWireEntityPosition(target).IsBuildingAddress())
			|| (!host && identified && (msg.Health is not { } health || health < 0f || !float.IsFinite(health))))
		{
			return;
		}

		if (host || !identified)
		{
			msg.Health = null;
		}

		ctx.World.FireBuildingEntityDamagedReceived(msg);
		if (host && (!identified || msg.Health is not null))
		{
			ctx.Session.BroadcastExcept(sender, NetMsg.BuildingEntityDamaged, msg);
			if (msg.Contact == SawContact.Body)
			{
				// A simultaneous impact can change the base for the native multiplicative wear.
				// Correct the owner without replaying its sound, sprite or cooldown.
				ctx.Session.SendTo(sender, NetMsg.BuildingEntityDamaged, new BuildingEntityDamagedMsg
				{
					Position = msg.Position,
					Target = msg.Target,
					Generation = msg.Generation,
					Damage = msg.Damage,
					Health = msg.Health,
				});
			}
		}

		_log.LogInformation("Building hit at ({X}, {Y}) for {Damage}, prefab {Prefab}, committed health {Health}.",
			msg.Position.X, msg.Position.Y, msg.Damage, msg.Target?.PrefabId, msg.Health);
	}
}
