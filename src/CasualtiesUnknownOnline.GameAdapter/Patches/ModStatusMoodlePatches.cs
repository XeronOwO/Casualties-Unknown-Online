using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.GameAdapter.ModStatus;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using System;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Mod-status vanilla moodle-row hooks (phase 3 local UI seam). The moodle
/// manager clears and rebuilds its rows every ~0.5 s; important (main-row)
/// mod moodles are added in the <c>AddAllMoodles</c> prefix before the native
/// method flips <c>sideMoodles</c>, so they appear in the main row. The
/// postfix adds non-important mod moodles after the native side moodles.
/// </summary>
internal static class ModStatusMoodlePatches
{
	internal static float IconScale(float width, float height, float frameWidth, float frameHeight) =>
		width > 0 && height > 0 && frameWidth > 0 && frameHeight > 0
			? Math.Min(1f, Math.Min(frameWidth / width, frameHeight / height))
			: 1f;

	[HarmonyPatch(typeof(MoodleManager), "AddAllMoodles")]
	internal static class ModMoodlePatch
	{
		private static void Prefix(MoodleManager __instance) =>
			PatchBridge.Impl?.ApplyModMoodles(__instance, importantRow: true);

		private static void Postfix(MoodleManager __instance) =>
			PatchBridge.Impl?.ApplyModMoodles(__instance, importantRow: false);
	}

	[HarmonyPatch(typeof(Moodle), "Start")]
	internal static class MoodleAnimationPatch
	{
		private static void Postfix(Moodle __instance)
		{
			if (__instance == null || string.IsNullOrWhiteSpace(__instance.type)) // Unity object — ==
			{
				return;
			}

			if (!__instance.type.StartsWith(ModStatusMoodleProjection.IconPrefix, StringComparison.Ordinal)
				|| __instance.transform.childCount == 0)
			{
				return;
			}

			var image = __instance.transform.GetChild(0).GetComponent<Image>();
			if (image == null) // Unity object — ==
			{
				return;
			}

			// Native SetNativeSize uses the sprite's world density. Fit mod art once
			// before drawing, leaving the frame, its flash and the tooltip hit area intact.
			var frame = __instance.GetComponent<RectTransform>().rect;
			var size = image.rectTransform.rect.size;
			var scale = IconScale(size.x, size.y, frame.width, frame.height);
			if (scale < 1f)
			{
				image.rectTransform.sizeDelta = size * scale;
			}
			image.preserveAspect = true;

			if (!TryGetAnimation(__instance.type, out var frames, out var framesPerSecond, out var loop))
			{
				return;
			}
			var animator = image.GetComponent<CustomImageAnimator>();
			if (animator == null) // Unity object — ==
			{
				animator = image.gameObject.AddComponent<CustomImageAnimator>();
			}

			animator.SetAnimation(frames, framesPerSecond, loop);
		}

		private static bool TryGetAnimation(
			string type,
			out Sprite[] frames,
			out float framesPerSecond,
			out bool loop)
		{
			if (MoodleAnimationRegistry.TryGet(type, out frames, out framesPerSecond, out loop))
			{
				return true;
			}

			var stripped = StripTrailingDigits(type);
			if (!string.Equals(stripped, type, StringComparison.Ordinal)
				&& MoodleAnimationRegistry.TryGet(stripped, out frames, out framesPerSecond, out loop))
			{
				return true;
			}

			frames = [];
			framesPerSecond = 0f;
			loop = true;
			return false;
		}

		private static string StripTrailingDigits(string value)
		{
			var end = value.Length;
			while (end > 0 && char.IsDigit(value[end - 1]))
			{
				end--;
			}

			return value.Substring(0, end);
		}
	}
}
