using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// A rider has support even in midair. The normal update on waking and the
/// frozen sleep pass both call this method. Keep the carrier's velocity and
/// real ground contact for gameplay, and drive the animation relative to the
/// rider's support. Otherwise the air crouch and the tilt from getting up
/// from the floor can rotate the torso past horizontal.
/// </summary>
[HarmonyPatch(typeof(Body), "HandleVisuals")]
internal static class RiderVisualsPatch
{
	private static void Prefix(Body __instance, out (bool Supported, bool Grounded, Vector2 Velocity) __state)
	{
		__state = default;
		if (!__instance.standing || (!CarriedBodyDriver.IsCarrying(__instance)
			&& !(__instance.TryGetComponent<RemoteBodyDriver>(out var driver) && driver.IsCarriedRider)))
		{
			return;
		}

		__state = (true, __instance.grounded, __instance.rb.velocity);
		__instance.rb.velocity = Vector2.zero;
		__instance.grounded = true;
		__instance.accelRot = 0f;
	}

	private static void Finalizer(Body __instance, (bool Supported, bool Grounded, Vector2 Velocity) __state)
	{
		if (__state.Supported)
		{
			__instance.grounded = __state.Grounded;
			__instance.rb.velocity = __state.Velocity;
		}
	}
}
