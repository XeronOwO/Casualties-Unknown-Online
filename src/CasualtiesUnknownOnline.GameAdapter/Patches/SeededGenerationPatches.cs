using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class SeededGenerationPatches
{
	[HarmonyPatch(typeof(SeasonalManager), nameof(SeasonalManager.GetSeasonalEvent))]
	internal static class SeasonPatch
	{
		private static bool Prefix(ref SeasonalManager.SeasonalEventType __result)
		{
			if (WorldGenRandomIsolation.Season is not { } season)
			{
				return true;
			}
			__result = (SeasonalManager.SeasonalEventType)season;
			return false;
		}
	}

	[HarmonyPatch(typeof(CorpseScript), "Awake")]
	internal static class CorpseCreatedPatch
	{
		private static void Postfix(CorpseScript __instance) => SeededObjectStarts.Reserve(__instance, 10);
	}

	[HarmonyPatch(typeof(CorpseScript), "Start")]
	internal static class CorpseScriptDraw
	{
		[HarmonyPriority(Priority.First)]
		private static void Prefix(CorpseScript __instance, out SeededObjectStarts.Scope? __state) =>
			__state = SeededObjectStarts.Begin(__instance);

		private static void Finalizer(SeededObjectStarts.Scope? __state) => SeededObjectStarts.Restore(__state);
	}

	[HarmonyPatch(typeof(PlushScript), "Start")]
	internal static class PlushScriptDraw
	{
		[HarmonyPriority(Priority.First)]
		private static void Prefix(PlushScript __instance, out SeededObjectStarts.Scope? __state) =>
			__state = SeededObjectStarts.Begin(__instance);

		private static void Finalizer(SeededObjectStarts.Scope? __state) => SeededObjectStarts.Restore(__state);
	}

	[HarmonyPatch(typeof(NonDescriptCan), "Start")]
	internal static class NonDescriptCanDraw
	{
		[HarmonyPriority(Priority.First)]
		private static void Prefix(NonDescriptCan __instance, out SeededObjectStarts.Scope? __state) =>
			__state = SeededObjectStarts.Begin(__instance);

		private static void Finalizer(SeededObjectStarts.Scope? __state) => SeededObjectStarts.Restore(__state);
	}

	[HarmonyPatch(typeof(SurvivorNote), "Start")]
	internal static class SurvivorNoteDraw
	{
		[HarmonyPriority(Priority.First)]
		private static void Prefix(SurvivorNote __instance, out SeededObjectStarts.Scope? __state) =>
			__state = SeededObjectStarts.Begin(__instance);

		private static void Finalizer(SeededObjectStarts.Scope? __state) => SeededObjectStarts.Restore(__state);
	}
}
