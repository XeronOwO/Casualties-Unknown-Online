using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// CUO has no selected single-player file. Avoid probing the native path
/// even when a caller asks outside the menu's RefreshSaves flow.
/// </summary>
[HarmonyPatch(typeof(SaveSystem), "HasSave")]
internal static class SaveSystemHasSavePatch
{
	private static bool Prefix(ref bool __result)
	{
		if (PatchBridge.Impl is null)
		{
			return true;
		}

		__result = false;
		return false;
	}
}
