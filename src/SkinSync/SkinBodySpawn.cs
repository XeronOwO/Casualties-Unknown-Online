using HarmonyLib;

namespace SkinSyncMod;

[HarmonyPatch(typeof(Body), "Awake")]
internal static class SkinBodySpawn
{
	[HarmonyPostfix]
	private static void Observe(Body __instance) => SkinBodies.Track(__instance);
}
