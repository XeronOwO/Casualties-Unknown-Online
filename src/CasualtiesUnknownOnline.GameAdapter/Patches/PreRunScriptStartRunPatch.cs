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
/// The native pre-run menu owns the selected settings, including custom edits.
/// This hook observes them for multiplayer; it does not change them.
/// </summary>
[HarmonyPatch(typeof(PreRunScript), "StartRun")]
internal static class PreRunScriptStartRunPatch
{
	private static bool Prefix(PreRunScript __instance)
	{
		var bridge = PatchBridge.Impl;
		if (bridge is null || HarmonyTraverse.HasStartedLoading(__instance))
		{
			return true;
		}

		if (!bridge.OnGuestStartAttempt())
		{
			return false;
		}

		// Let native StartRun display its own warning without starting a CUO run.
		if (PlayerPrefs.GetInt("didbasiccourse") == 0)
		{
			return true;
		}

		bridge.OnWorldJoinRequested(isTutorial: false);
		return true;
	}
}
