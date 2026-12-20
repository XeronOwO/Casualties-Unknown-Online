using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>A decal can outlive its layer's chunk event table during regeneration.</summary>
internal static class GroundBloodChunkPatch
{
	[HarmonyPatch(typeof(GroundBlood), "Start")]
	internal static class Register
	{
		private static bool Prefix(GroundBlood __instance) => WorldBloodReplay.ChunkIsReady(__instance.transform.position);
	}

	[HarmonyPatch(typeof(GroundBlood), "OnDestroy")]
	internal static class Unregister
	{
		private static bool Prefix(GroundBlood __instance) => WorldBloodReplay.ChunkIsReady(__instance.transform.position);
	}
}
