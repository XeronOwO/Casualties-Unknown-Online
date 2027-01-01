using System.Collections.Generic;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>The native render callback nominates nearby traders. An open menu belongs to the one the player used.</summary>
internal static class TraderAccess
{
	internal static bool Available(TraderScript? trader) =>
		trader != null && trader.isActiveAndEnabled && trader.TryGetComponent<BuildingEntity>(out var building)
		&& TradeStockMachine.CanTrade(building.health, trader.hostility);

	internal static bool CanReach(PlayerCamera? camera, TraderScript trader) =>
		camera != null && Available(trader) && camera.body != null && camera.body.alive
		&& Vector2.Distance(camera.body.transform.position, trader.transform.position) < 6f;

	internal static bool HasDistantVisitor(TraderScript trader, IReadOnlyList<PlayerEntity> visitors)
	{
		var position = (Vector2)trader.transform.position;
		var camera = PlayerCamera.main;
		if (camera != null && camera.body != null && Vector2.Distance(camera.body.transform.position, position) < 12f)
		{
			return false;
		}

		for (var i = 0; i < visitors.Count; i++)
		{
			var player = visitors[i];
			if (player.Alive && Vector2.Distance(new Vector2(player.Position.X, player.Position.Y), position) < 12f)
			{
				return true;
			}
		}

		return false;
	}

	internal static TraderScript? OpenTrader(PlayerCamera camera) =>
		PatchBridge.Impl is { IsSessionActive: true } && camera != null && camera.tradeMenu != null && camera.tradeMenu.activeSelf
			? camera.currentTrader : null;

	internal static void Restore(PlayerCamera camera, TraderScript? selected)
	{
		if (selected == null || camera == null || !camera.tradeMenu.activeSelf)
		{
			return;
		}

		if (CanReach(camera, selected))
		{
			camera.currentTrader = selected;
			camera.lastTrader = selected;
			return;
		}

		camera.currentTrader = null;
		camera.ToggleTradeMenu();
	}
}
