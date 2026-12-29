using System;
using CasualtiesUnknownOnline.GameAdapter.OnlineUi;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(Locale), nameof(Locale.GetOther))]
internal static class ModKeybindLabelPatch
{
	private static bool Prefix(string str, ref string __result)
	{
		if (str != null && str.StartsWith("gamesetcuo:", StringComparison.Ordinal)
			&& NativeKeybinds.Current is { } keys && keys.TryLabel(str, out var value))
		{
			__result = value;
			return false;
		}
		return true;
	}
}
