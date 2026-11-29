using System.Collections;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>The endless Heart starts a shared generation. Only the host runs that native cutscene.</summary>
[HarmonyPatch(typeof(BlueHeart), nameof(BlueHeart.Cutscene))]
internal static class BlueHeartCutscenePatch
{
	private static readonly AccessTools.FieldRef<BlueHeart, bool> CutsceneStarted = AccessTools.FieldRefAccess<BlueHeart, bool>("cutsceneStarted");

	private static bool Prefix(BlueHeart __instance, ref IEnumerator __result)
	{
		if (PatchBridge.Impl is not { IsSessionActive: true, IsHostMode: false }
			|| !WorldGeneration.GetRunSettingBool("endless"))
		{
			return true;
		}

		// BlueHeart.Update locks the local body immediately before calling Cutscene.
		if (CutsceneStarted(__instance) && PlayerCamera.main != null && PlayerCamera.main.body != null) // Unity objects — ==
		{
			PlayerCamera.main.body.forceNoMovement = false;
		}

		__result = NoLocalReset();
		return false;
	}

	private static IEnumerator NoLocalReset()
	{
		yield break;
	}
}
