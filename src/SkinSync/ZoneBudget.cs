using System;

namespace SkinSyncMod;

internal static class ZoneBudget
{
	public const int MaxLiveParticles = 32;
	public const int MaxZones = 16;
	public static bool Emits(float rate) => float.IsFinite(rate) && rate > 0f;
	public static float Rate(float rate) => Emits(rate) ? Math.Min(rate, 20f) : 0f;
}
