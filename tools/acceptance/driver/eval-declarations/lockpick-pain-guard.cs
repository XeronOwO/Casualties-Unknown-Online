// eval declaration: lockpick-pain-guard
// declares: AcceptanceLockpickPainGuard
// serves: lockpick. Stage the pointer and the bound key, leaving hand physics and completion to the game.
using System.Collections;
using System.Reflection;
using UnityEngine;

public static class AcceptanceLockpickPainGuard
{
	public static string Trace = "idle";
	public static float Pain;
	public static float Baseline;
	public static float Progress;
	public static float Health;
	public static bool Running;
	static MethodInfo release;
	static KeyCode attack;
	static int attempt;

	public static void Stop()
	{
		attempt++;
		Running = false;
		if (release != null) { release.Invoke(null, new object[] { attack }); release = null; }
	}

	public static string Start()
	{
		Stop();
		var game = MinigameBase.main;
		var pick = game == null ? null : game.currentMinigame as LockpingMinigame;
		if (pick == null || game.body == null || pick.toDestroy == null) { return "no-lock"; }
		var vi = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput, CasualtiesUnknownOnline.Acceptance");
		if (vi == null) { return "no-virtual-input"; }
		const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		vi.GetMethod("Install", flags).Invoke(null, new object[] { false });
		vi.GetMethod("ClearButtons", flags).Invoke(null, null);
		attack = KeyBinds.GetBind("attack");
		release = vi.GetMethod("ReleaseKey", flags);
		Pain = Baseline = game.body.averagePain;
		Progress = 0f;
		Health = pick.toDestroy.health;
		Trace = "aiming";
		Running = true;
		game.StartCoroutine(Watch(game, pick, vi.GetMethod("MoveTo", flags), vi.GetMethod("PressKey", flags), attempt));
		return "started";
	}

	static IEnumerator Watch(MinigameBase game, LockpingMinigame pick, MethodInfo move, MethodInfo press, int id)
	{
		var end = Time.realtimeSinceStartup + 45f;
		var stalled = Time.realtimeSinceStartup + 12f;
		var angle = pick.correctAngle * Mathf.Deg2Rad;
		var goal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 220f;
		try {
			while (id == attempt && game != null && game.body != null && Time.realtimeSinceStartup < end && Time.realtimeSinceStartup < stalled) {
				Pain = game.body.averagePain;
				// The native turn uses scaled game time. A slow but advancing turn is still live.
				if (pick.lockProgress > Progress) { stalled = Time.realtimeSinceStartup + 12f; }
				Progress = pick.lockProgress;
				Health = pick.toDestroy == null ? 0f : pick.toDestroy.health;
				if (game.currentMinigame != pick) { Trace = "closed"; yield break; }
				if (Pain > Baseline) { Trace = "pain"; yield break; }
				if (Trace == "aiming") {
					var point = (Vector2)game.minigameScreen.position + goal * PlayerCamera.uiScale;
					move.Invoke(null, new object[] { point.x, point.y });
					// The first press freezes the native hand. A moving hand can miss on the next physics step.
					if (pick.MaxTurnProgress() == 1f && (game.handPos - goal).sqrMagnitude < 1f
						&& game.handVelocity.sqrMagnitude < 0.05f && !game.handStoppedClicking) {
						press.Invoke(null, new object[] { attack });
						Trace = "holding";
						stalled = Time.realtimeSinceStartup + 12f;
					}
				}
				yield return null;
			}
			if (id == attempt) { Trace = "timeout-" + Trace; }
		} finally { if (id == attempt) { Stop(); } }
	}
}
