using HarmonyLib;
using UnityEngine;

namespace SkinSyncMod;

// No call to Play or Instantiate. Only tint the native one-shot for the duration of the impact.
[HarmonyPatch(typeof(Body), nameof(Body.DoFurTuft))]
internal static class SkinFurColor
{
	[HarmonyPrefix]
	private static void Before(Body __instance, out Gradient? __state)
	{
		__state = null;
		var key = SkinApplier.GetActiveSkinForBody(__instance);
		if (__instance.furColors == null || key == null || FurPaletteExtractor.TryGetPalette(key) is not { Length: > 0 } colors)
		{
			return;
		}
		var tint = new Gradient();
		tint.SetKeys(new[] { new GradientColorKey(colors[0], 0f), new GradientColorKey(colors[^1], 1f) },
			new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
		__state = __instance.furColors;
		__instance.furColors = tint;
	}

	[HarmonyFinalizer]
	private static void After(Body __instance, Gradient? __state)
	{
		if (__state != null)
		{
			__instance.furColors = __state;
		}
	}
}
