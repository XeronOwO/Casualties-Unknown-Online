using System;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

internal static class MeleeRecovery
{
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
