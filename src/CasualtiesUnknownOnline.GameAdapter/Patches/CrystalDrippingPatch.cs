using CasualtiesUnknownOnline.GameAdapter.World;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Dripping crystal (guest session): the drip writes the fluid grid — the
/// HOST's grid is the authority (the stream carries its drips). CrystalDripping
/// is INTERNAL to the game assembly, so this Prefix is installed dynamically
/// beside CrystalFragile/CrystalElectric (the InstallDynamicPatches pattern);
/// only its Update is intercepted — the Start visual (the 0.7 x scale) runs
/// untouched. The host starts dripping once the generator releases the grid.
/// </summary>
internal static class CrystalDrippingPatch
{
	internal static bool Prefix() => PatchBridge.Impl is not { IsSessionActive: true } bridge || (bridge.IsHostMode && FluidWorldSync.Ready);
}
