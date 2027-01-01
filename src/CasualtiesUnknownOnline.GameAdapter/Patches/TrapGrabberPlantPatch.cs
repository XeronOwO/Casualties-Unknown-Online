using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Grabber plant → EnemyEffectMsg.GrabberGrabbed (repeatable — every 5 s):
/// the tendrils grabbed the LOCAL body (GrabberPlant.cs:75-90 — the grab's
/// ragdoll/scream ride the entity-state stream and the speech domain; the
/// tendril animation is Update-driven on every side). The verified no-grab →
/// grab transition reports the post-grab shock/eye-panic terminal state as the
/// dedicated enemy-effect event, never the 1 Hz snapshot.
/// </summary>
[HarmonyPatch(typeof(GrabberPlant), "Update")]
internal static class TrapGrabberPlantPatch
{
	private static void Prefix(ref Rigidbody2D? ___grabBody, ref float ___grabbedTime,
		out (bool Held, float? PreviousTime) __state)
	{
		__state = (___grabBody != null, null);
		if (NoClipFlight.Active)
		{
			// Keep native tendril animation and audio. Close only the local
			// contact interval for this update, preserving its real cooldown.
			__state.PreviousTime = ___grabbedTime;
			___grabBody = null;
			___grabbedTime = Time.time;
		}
	}

	private static void Postfix(Rigidbody2D? ___grabBody, ref float ___grabbedTime,
		(bool Held, float? PreviousTime) __state)
	{
		if (__state.PreviousTime is { } previous)
		{
			___grabbedTime = previous;
			return;
		}

		if (__state.Held || ___grabBody == null)
		{
			return;
		}

		var playerCamera = PlayerCamera.main;
		var body = playerCamera != null ? playerCamera.body : null;
		if (body != null) // Unity object — ==
		{
			PatchBridge.Impl?.OnGrabberGrabbed(body);
		}
	}
}
