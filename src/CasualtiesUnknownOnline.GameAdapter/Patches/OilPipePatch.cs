using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Oil pipes write the finished host grid. The stream carries their output to guests.
/// </summary>
[HarmonyPatch(typeof(OilPipeScript), "Update")]
internal static class OilPipePatch
{
	private static bool Prefix() => PatchBridge.Impl is not { IsSessionActive: true } bridge || (bridge.IsHostMode && FluidWorldSync.Ready);
}
