using System.Collections;
using CasualtiesUnknownOnline.GameState.Domains.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The native scarf branch submits the host's choice before starting the cutscene.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), "MercEnding")]
internal static class MercEndingPatch
{
	private static bool Prefix(WorldGeneration __instance, ref IEnumerator __result) =>
		PatchBridge.Ending?.RedirectEnding(__instance, RunEnding.Merc, ref __result) ?? true;
}
