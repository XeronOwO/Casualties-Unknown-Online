using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Keep the localized button label without enumerating or parsing single-player files.</summary>
[HarmonyPatch(typeof(PreRunScript), nameof(PreRunScript.RefreshSaves))]
internal static class PreRunScriptRefreshSavesPatch
{
	private static bool Prefix(PreRunScript __instance)
	{
		if (PatchBridge.Impl is null)
		{
			return true;
		}

		__instance.saveTimeText.text = Locale.GetOther("savecontinuemenu");
		return false;
	}
}
