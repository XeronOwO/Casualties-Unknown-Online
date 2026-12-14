// eval declaration: world-drink
// declares: AcceptanceWorldDrink
// serves: world-drink
using System;
using CasualtiesUnknownOnline.Runtime;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using HarmonyLib;
using UnityEngine;

public static class AcceptanceWorldDrink
{
	static Harmony hooks;
	static IWorldControl control;
	static FluidManager grid;
	static Vector2Int cell;
	static byte original;
	static int sent, received, type, applied;

	public static void Sent(FluidInteractionMsg msg)
	{
		if (msg.X == cell.x && msg.Y == cell.y) sent++;
	}

	static void Received(ulong sender, FluidInteractionMsg msg)
	{
		if (msg.X != cell.x || msg.Y != cell.y) return;
		received++;
		type = msg.Liquid;
		applied = grid.GetLiquid(cell.x, cell.y);
	}

	static void Stop()
	{
		if (control != null) control.FluidInteractionReceived -= Received;
		if (hooks != null) hooks.UnpatchSelf();
		if (grid != null && grid == FluidManager.main) grid.SetLiquid(cell.x, cell.y, original);
		control = null;
		hooks = null;
		grid = null;
	}

	public static string Run(string mode, int x, int y, int liquid)
	{
		if (mode == "stop") {
			Stop();
			return "{\"ok\":true}";
		}
		var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
		var world = WorldGeneration.world;
		if (body == null || world == null || FluidManager.main == null) return "{\"ok\":false}";
		if (mode == "begin") {
			Stop();
			// Keep this one-cell fixture outside the players' simulated viewports.
			var at = world.WorldToBlockPos(body.transform.position);
			cell = x == 0 ? new Vector2Int(at.x < world.width / 2 ? (int)world.width - 8 : 8, 8) : new Vector2Int(x, y);
			if (Math.Abs(at.x - cell.x) < 96 && Math.Abs(at.y - cell.y) < 96) return "{\"ok\":false}";
			grid = FluidManager.main;
			original = grid.GetLiquid(cell.x, cell.y);
			control = (IWorldControl)CuoBootstrap.Services.GetService(typeof(IWorldControl));
			control.FluidInteractionReceived += Received;
			hooks = new Harmony("cuo.acceptance.worlddrink");
			var channel = typeof(IWorldControl).Assembly.GetType("CasualtiesUnknownOnline.Runtime.Session.World.EntityEventChannel", true);
			hooks.Patch(AccessTools.Method(channel, "SendFluidInteraction"), prefix: new HarmonyMethod(typeof(AcceptanceWorldDrink).GetMethod("Sent")));
		}
		if (grid == null || grid != FluidManager.main) return "{\"ok\":false}";
		if (mode == "stage" || mode == "drink") {
			sent = received = type = 0;
			applied = -1;
			grid.SetLiquid(cell.x, cell.y, (byte)liquid);
		}
		var before = grid.GetLiquid(cell.x, cell.y);
		if (mode == "drink") grid.DrinkLiquid(cell, body);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = cell.x, y = cell.y, before,
			after = grid.GetLiquid(cell.x, cell.y), sent, received, type, applied });
	}
}
