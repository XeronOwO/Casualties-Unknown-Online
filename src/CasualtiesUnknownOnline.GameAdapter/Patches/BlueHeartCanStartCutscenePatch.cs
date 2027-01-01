using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(BlueHeart), "get_canStartCutscene")]
internal static class BlueHeartCanStartCutscenePatch
{
	// Keep native trap removal and proximity effects running; only admission to the local animation changes.
	private static void Postfix(ref bool __result)
	{
		if (NoClipFlight.Active)
		{
			__result = false;
			return;
		}

		if (__result && PlayerCamera.main != null && PlayerCamera.main.body != null
			&& !WorldGeneration.GetRunSettingBool("endless"))
		{
			__result = PatchBridge.LayerAdvance?.MayStartLocalHeart(PlayerCamera.main.body) ?? true;
		}
	}
}
