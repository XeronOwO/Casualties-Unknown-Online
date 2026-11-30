using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

internal static class LabGuardDoorPatches
{
	[HarmonyPatch(typeof(GuardSpawner), nameof(GuardSpawner.CreateGuard))]
	internal static class CreateGuardPatch
	{
		private static bool Prefix(GuardSpawner __instance) =>
			PatchBridge.Ending?.BeforeLabGuardSpawn(__instance) ?? true;
	}

	[HarmonyPatch(typeof(GuardSpawner), "OnWillRenderObject")]
	internal static class DoorRenderPatch
	{
		private static void Prefix(GuardSpawner __instance, out float __state)
		{
			__state = __instance.openProgress;
			__instance.openProgress = PatchBridge.Ending?.LabGuardDoorRenderProgress(__instance) ?? __state;
		}

		private static void Finalizer(GuardSpawner __instance, float __state) =>
			__instance.openProgress = __state;
	}
}
