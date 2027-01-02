using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Run-start gates: StartRun/LoadRun/StartTutorial are the three ways to enter
/// a world. In a session only the host may do so — a guest's world must follow
/// the host's (WorldJoin is the only entry); starting on its own would create
/// a world the host does not know. A fresh host start waits in the menu
/// until the party has chosen. Only then send WorldJoin and enter the native transition.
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

		// The first-play warning precedes the host's offer. A guest always
		// reaches the portrait confirmation, even without a solo course.
		var warning = CourseCompleted("didbasiccourse") == 0;
		if (!bridge.OnGuestStartAttempt(warning ? null : __instance))
		{
			return false;
		}
		if (warning)
		{
			return true;
		}

		bridge.OnWorldJoinRequested(isTutorial: false);
		return true;
	}
	// Only the host can decide to launch a tutorial. A guest follows the invited route
	// without pretending they finished a solo course or touching PlayerPrefs.
	private static int CourseCompleted(string key) =>
		key == "didbasiccourse" && PatchBridge.Impl is { IsSessionActive: true, IsHostMode: false }
			? 1 : PlayerPrefs.GetInt(key);

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
		instructions.MethodReplacer(AccessTools.Method(typeof(PlayerPrefs), nameof(PlayerPrefs.GetInt), [typeof(string)]),
			AccessTools.Method(typeof(PreRunScriptStartRunPatch), nameof(CourseCompleted)));
}
