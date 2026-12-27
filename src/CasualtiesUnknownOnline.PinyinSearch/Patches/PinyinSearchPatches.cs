using System;
using System.Diagnostics;
using CasualtiesUnknownOnline.PinyinSearch.Core;
using CasualtiesUnknownOnline.PinyinSearch.Core.Search;
using HarmonyLib;

namespace CasualtiesUnknownOnline.PinyinSearch.Patches;

/// <summary>
/// Pinyin search on the game's own crafting search box. The player keeps using
/// the native field, the native list, the native "clear" button and the native
/// category buttons; only the matching rule is extended, and only while the
/// mod's switch is on.
///
/// The native filter is <c>simpleName.Contains(recipeFilter, OrdinalIgnoreCase)</c>
/// inside a compiler-generated lambda. Two shapes were measured dead on the live
/// client (batch 20261108): a hook on <c>Recipe.get_simpleName</c> can only
/// REMOVE rows, because the predicate still runs its own <c>Contains</c> on the
/// returned name; a transpiler on <c>RefreshRecipeList</c> finds no comparison
/// call, because the call lives in the lambda's own method. The extension
/// therefore lands on the comparison itself — the
/// <c>string.Contains(string, StringComparison)</c> overload — for the duration
/// of exactly one refresh, and answers the pinyin question before the native
/// comparison runs.
/// </summary>
internal static class PinyinSearchPatches
{
	private const double SlowRefreshThresholdMilliseconds = 50;

	/// <summary>
	/// Opens and closes the query scope around exactly one native refresh, so
	/// the comparison hook below is inert everywhere else.
	/// </summary>
	[HarmonyPatch(typeof(PlayerCamera), "RefreshRecipeList")]
	internal static class RefreshRecipeListPatch
	{
		private static void Prefix(PlayerCamera __instance, out long __state)
		{
			__state = 0;
			var startedAt = PinyinSearchGate.Enabled && !string.IsNullOrEmpty(__instance.recipeFilter)
				? Stopwatch.GetTimestamp()
				: 0;
			RecipeSearchScope.Begin(__instance);
			if (RecipeSearchScope.IsFiltering)
			{
				__state = startedAt;
			}
		}

		/// <summary>Runs even when the native body throws, so a failed refresh cannot leave the borrowed scope open into the next frame.</summary>
		private static Exception? Finalizer(Exception? __exception, long __state)
		{
			var queryLength = RecipeSearchScope.Query?.Length ?? 0;
			var comparisonCount = RecipeSearchScope.ComparisonCount;
			RecipeSearchScope.End();

			if (__exception is not null)
			{
				var stack = string.IsNullOrEmpty(__exception.StackTrace)
					? string.Empty
					: Environment.NewLine + __exception.StackTrace;
				PinyinSearchGate.Log?.LogError(
					$"[Pinyin] crafting refresh threw {__exception.GetType().FullName}.{stack}");
			}

			if (__state != 0)
			{
				var elapsedMilliseconds = (Stopwatch.GetTimestamp() - __state) * 1000.0 / Stopwatch.Frequency;
				if (elapsedMilliseconds >= SlowRefreshThresholdMilliseconds)
				{
					PinyinSearchGate.Log?.LogWarning(
						$"[Pinyin] crafting refresh took {elapsedMilliseconds:F1} ms "
						+ $"(query length: {queryLength}; string comparisons: {comparisonCount}).");
				}
			}

			return __exception;
		}
	}

	/// <summary>
	/// The extended comparison: inside the scope, a name that matches by literal
	/// substring or by pinyin answers true; anything else (and every call
	/// outside the scope) runs the native comparison unchanged.
	/// </summary>
	[HarmonyPatch(typeof(string), nameof(string.Contains), [typeof(string), typeof(StringComparison)])]
	internal static class StringContainsPatch
	{
		private static bool Prefix(string __instance, string value, StringComparison comparisonType, ref bool __result)
		{
			if (!RecipeSearchScope.IsFiltering || string.IsNullOrEmpty(value) || string.IsNullOrEmpty(__instance))
			{
				return true;
			}

			RecipeSearchScope.RecordComparison();

			if (NameSearchMatcher.Matches(__instance, value))
			{
				__result = true;
				return false;
			}

			return true;
		}
	}
}
