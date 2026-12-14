using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Loose containers can drain a different cell on each frame while settling into the new map.</summary>
[HarmonyPatch(typeof(WaterContainerItem), "Update")]
internal static class FluidAutoFillPatch
{
	private static bool Prefix() => PatchBridge.Impl is not { IsSessionActive: true } || FluidWorldSync.Ready;
}
