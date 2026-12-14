using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>The game's Continue button opens the selected CUO world directly.</summary>
[HarmonyPatch(typeof(PreRunScript), nameof(PreRunScript.ToggleSaveMenu))]
internal static class PreRunScriptToggleSaveMenuPatch
{
	private static bool Prefix(PreRunScript __instance)
	{
		if (PatchBridge.Impl is null)
		{
			return true;
		}

		PlayerCamera.PlayUISound("miniclick", 1f);
		__instance.LoadRun(string.Empty, PreRunScript.characterSelected);
		return false;
	}
}
