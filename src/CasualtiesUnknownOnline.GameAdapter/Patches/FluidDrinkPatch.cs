using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// A player drank (FluidManager.DrinkLiquid — the full local effect ran: the
/// body effects landed and the local grid cell cleared). The consumption is
/// reported so the host clears its OWN grid (the authority) and relays; the
/// body effects ride the CharacterData report. Only the LOCAL player's drink
/// is reported — a clone never drinks.
/// </summary>
[HarmonyPatch(typeof(FluidManager), "DrinkLiquid")]
internal static class FluidDrinkPatch
{
	// Observe the cell before a custom liquid prefix can consume it and skip native code.
	[HarmonyPriority(Priority.First)]
	private static void Prefix(FluidManager __instance, Vector2Int pos, Body body, out byte __state)
	{
		__state = 0;
		if (PatchBridge.Impl is not { IsSessionActive: true } || !CaptureScopeGuard.IsLocalPlayerBody(body)
			|| (uint)pos.x >= (uint)__instance.fluid.GetLength(0) || (uint)pos.y >= (uint)__instance.fluid.GetLength(1))
		{
			return;
		}

		__state = __instance.fluid[pos.x, pos.y];
	}

	private static void Postfix(FluidManager __instance, Vector2Int pos, byte __state)
	{
		if (__state == 0 || __instance.fluid[pos.x, pos.y] != 0 || PatchBridge.Fluid is not { } fluid)
		{
			return;
		}

		fluid.OnFluidDrinkReported(pos, __state);
	}
}
