using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(SettingsMenu), nameof(SettingsMenu.ResetToDefault))]
internal static class ModKeybindResetPatch
{
	private static void Postfix() => NativeKeybinds.Current?.Reset();
}
