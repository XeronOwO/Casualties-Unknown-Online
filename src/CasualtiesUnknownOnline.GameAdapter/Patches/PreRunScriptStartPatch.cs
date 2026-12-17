using CasualtiesUnknownOnline.GameAdapter.Run;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Continue follows the selected CUO world. The guest menu guard also disables
/// this entry for lobby members.
/// </summary>
[HarmonyPatch(typeof(PreRunScript), "Start")]
internal static class PreRunScriptStartPatch
{
	private static void Prefix() => RunChallenges.Localize();

	private static void Postfix(PreRunScript __instance)
	{
		var bridge = PatchBridge.Impl;
		if (bridge is null || __instance?.loadButton == null) // Unity object — ==
		{
			return;
		}

		__instance.loadButton.interactable = bridge.HasRestorableWorld();
	}
}
