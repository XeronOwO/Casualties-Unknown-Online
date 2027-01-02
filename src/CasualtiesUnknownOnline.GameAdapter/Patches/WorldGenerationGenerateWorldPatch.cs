using System.Collections;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Resolve the layer baseline for solo, host and guest before driving the native
/// generation coroutine. The adapter isolates generation from real-time draws.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), "GenerateWorld")]
internal static class WorldGenerationGenerateWorldPatch
{
	private static void Prefix() => PatchBridge.WorldGen?.OnWorldGenerate(); // host: capture + publish params; guest: apply the host's

	private static void Postfix(WorldGeneration __instance, ref IEnumerator __result)
	{
		var adapter = PatchBridge.Impl;
		if (adapter is { IsWorldGenIsolated: true } && __result is not null)
		{
			__result = WorldGenRandomIsolation.Wrap(__instance, __result, adapter);
		}
	}
}
