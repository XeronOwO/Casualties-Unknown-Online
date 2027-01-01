using System;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>One layer modifier may call StartFill thousands of times in one update.
/// Keep native seed generation and admission limits on both sides of a session.</summary>
[HarmonyPatch(typeof(FluidManager), nameof(FluidManager.StartFill))]
internal static class FluidPlacementPatch
{
	[ThreadStatic]
	private static BoundedFluidFill? _scratch;

	private static bool Prefix(FluidManager __instance, Vector2Int pos, byte fill, int max)
	{
		if (PatchBridge.Impl is not { IsSessionActive: true } || WorldGeneration.world is not { } world
			|| __instance.fluid is not { } liquid || HarmonyTraverse.ReadWorldBlocks(world) is not { } blocks
			|| blocks.GetLength(0) != world.width || blocks.GetLength(1) != world.height
			|| liquid.GetLength(0) != world.width || liquid.GetLength(1) != world.height)
		{
			return true;
		}
		(_scratch ??= new BoundedFluidFill()).Apply(blocks, liquid, pos.x, pos.y, fill, max);
		return false;
	}
}
