using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Run;
using HarmonyLib;
using UnityEngine.EventSystems;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Decorate only the first tooltip chosen by the menu, after native localization.</summary>
[HarmonyPatch(typeof(UIUtil), nameof(UIUtil.GetUITooltip))]
internal static class DesolateTooltipPatch
{
	private static void Postfix(List<RaycastResult> UICasts, ref (string, string) __result)
	{
		if (string.IsNullOrEmpty(__result.Item1) || PreRunScript.instance == null)
		{
			return;
		}

		foreach (var hit in UICasts)
		{
			if (hit.gameObject.TryGetComponent<UITooltip>(out var tip))
			{
				__result.Item2 = RunChallenges.Description(tip.localeDesc, __result.Item2);
				return;
			}
		}
	}
}
