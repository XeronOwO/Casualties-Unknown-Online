using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

// SettingsMenu enumerates GetAllSettings. SaveSettings serializes Settings.settings directly.
// Give the menu a copy so mod rows participate in native capture without entering the game file.
[HarmonyPatch(typeof(Settings), nameof(Settings.GetAllSettings))]
internal static class ModKeybindRowsPatch
{
	private static void Postfix(ref List<Setting> __result) => NativeKeybinds.Current?.Append(ref __result);
}
