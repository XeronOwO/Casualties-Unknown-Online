using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Run-start gates: StartRun/LoadRun/StartTutorial are the three ways to enter
/// a world. In a session only the host may do so — a guest's world must follow
/// the host's (WorldJoin is the only entry); starting on its own would create
/// a world the host does not know. On the HOST, the entry ALSO fires the
/// WorldJoin instruction immediately — the guest starts its transition
/// animation and loading together with the host (not one animation late).
///
/// LoadRun is the native Continue entry, which decision 165 turns into the CUO
/// continue path: the host's click resolves to "restore the selected CUO world"
/// before the scene loads. Only the game's transition runs, with an empty
/// native save path and the character selected by the CUO restore.
/// </summary>
[HarmonyPatch(typeof(PreRunScript), "LoadRun")]
internal static class PreRunScriptLoadRunPatch
{
	private static bool Prefix(PreRunScript __instance, ref string fileName, ref int charLoad)
	{
		var bridge = PatchBridge.Impl;
		if (bridge is null || HarmonyTraverse.HasStartedLoading(__instance))
		{
			return true;
		}

		// A guest may only enter on the host's instruction; its LoadRun must not reach the restore.
		if (!bridge.OnGuestStartAttempt())
		{
			return false;
		}

		// A locked native menu must show its tutorial warning without arming any CUO restore.
		if (PlayerPrefs.GetInt("didbasiccourse") != 0 && !bridge.OnHostContinueRequested())
		{
			return false;
		}

		fileName = string.Empty;
		charLoad = PreRunScript.characterSelected;
		return true;
	}
}
