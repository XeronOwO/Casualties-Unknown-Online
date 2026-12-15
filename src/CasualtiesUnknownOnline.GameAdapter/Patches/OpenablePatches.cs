using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Native instant, lockpick and keypad success set health to zero synchronously.
/// Keep the exact live target for this invocation, including when the minigame closes.
/// </summary>
internal static class OpenablePatches
{
	private static BuildingEntity? Live(BuildingEntity? entity) => entity != null && entity.health > 0f ? entity : null;

	private static void ReportOpened(BuildingEntity? entity)
	{
		if (entity != null && entity.health == 0f)
		{
			PatchBridge.Impl?.OnBuildingEntityOpened(entity);
		}
	}

	[HarmonyPatch(typeof(Openable), "OnUse")]
	internal static class OpenableOnUsePatch
	{
		private static void Prefix(Openable __instance, out BuildingEntity? __state) =>
			__state = Live(__instance.GetComponent<BuildingEntity>());

		private static void Postfix(BuildingEntity? __state) => ReportOpened(__state);
	}

	[HarmonyPatch(typeof(LockpingMinigame), "Update")]
	internal static class LockpingMinigamePatch
	{
		private static void Prefix(LockpingMinigame __instance, out BuildingEntity? __state) =>
			__state = Live(__instance.toDestroy);

		private static void Postfix(BuildingEntity? __state) => ReportOpened(__state);
	}

	[HarmonyPatch(typeof(KeypadMinigame), "Update")]
	internal static class KeypadMinigamePatch
	{
		private static void Prefix(KeypadMinigame __instance, out BuildingEntity? __state) =>
			__state = Live(__instance.toDestroy);

		private static void Postfix(BuildingEntity? __state) => ReportOpened(__state);
	}
}
