using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Drinking updates the actor's own body. Only a matching, consumable grid cell
/// can be cleared and relayed. The periodic viewport restores rejected predictions
/// and covers bath-soiled water (LiquidAffect's SetLiquid(5)).
/// </summary>
internal sealed class FluidInteractionSync(IWorldControl world, ISessionControl session,
	GameAdapterLiquidTileContentProvider liquidTiles, ILogger<FluidInteractionSync> log)
{
	private readonly IWorldControl _world = world;
	private readonly ISessionControl _session = session;
	private readonly ILogger<FluidInteractionSync> _log = log;

	internal void BindToSession() => _world.FluidInteractionReceived += OnFluidInteraction;

	internal void Unbind() => _world.FluidInteractionReceived -= OnFluidInteraction;

	internal void OnDrinkReported(Vector2Int pos, byte liquid)
	{
		if (!_session.SessionActive || !FluidWorldSync.Ready || !liquidTiles.ConsumesCellOnDrink(liquid))
		{
			return;
		}

		_log.LogInformation("[Fluid] drink at=({X},{Y}) origin=Report. liquid={Liquid}.", pos.x, pos.y, liquid);
		_world.SendFluidInteraction(new FluidInteractionMsg
		{
			Kind = FluidInteractionMsg.KindDrink,
			X = pos.x,
			Y = pos.y,
			Liquid = liquid,
		});
	}

	private void OnFluidInteraction(ulong sender, FluidInteractionMsg msg)
	{
		if (msg.Kind != FluidInteractionMsg.KindDrink || !_session.SessionActive || !FluidWorldSync.Ready)
		{
			return;
		}

		var fluid = FluidManager.main;
		var x = msg.X;
		var y = msg.Y;
		if (fluid == null || (uint)x >= (uint)fluid.fluid.GetLength(0) || (uint)y >= (uint)fluid.fluid.GetLength(1))
		{
			return;
		}

		if (fluid.fluid[x, y] != msg.Liquid || !liquidTiles.ConsumesCellOnDrink(msg.Liquid))
		{
			return;
		}

		fluid.fluid[x, y] = 0;
		if (_session.Role == SessionRole.Host)
		{
			_world.BroadcastFluidInteraction(sender, msg);
		}

		_log.LogInformation("[Fluid] drink applied at=({X},{Y}) from {Sender}.", msg.X, msg.Y, sender);
	}
}
