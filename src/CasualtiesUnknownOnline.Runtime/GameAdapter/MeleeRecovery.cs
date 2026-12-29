using System;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal static class MeleeRecovery
{
	// Both the native hit and the local player trace are final for this swing.
	// Keep an existing longer recovery and apply fatigue once in the caller.
	internal static float Committed(float native, float swing, float contactScale, bool hit) =>
		hit ? Math.Max(native, swing * Math.Max(1f, contactScale * 3.5f)) : native;

	// The last two exertion levels begin below 35 and at 15 stamina (MoodleManager).
	// Use the character's own strength curve, with at most one extra recovery period.
	internal static float Multiplier(float stamina, float strength, bool physical, bool costsStamina)
	{
		if (!physical || !costsStamina || stamina >= 35f)
		{
			return 1f;
		}

		return 1f + Math.Min(1f, (35f - stamina) / 20f) * (1f - Math.Clamp(strength, 0f, 1f));
	}
}
