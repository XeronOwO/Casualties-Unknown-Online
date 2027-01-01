// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using HarmonyLib;
using UnityEngine.UI;

namespace SkinSyncMod.Patches;

/// <summary>在 WoundView.AddImageToLimb 动态生成伤口贴片后按受伤肢体所属躯体替换为自定义贴图，规避面板目标还原顺序竞态。</summary>
[HarmonyPatch(typeof(WoundView), nameof(WoundView.AddImageToLimb))]
public static class WoundViewAddImageSkinPatch
{

	[HarmonyPostfix]
	public static void Postfix(WoundView __instance, Limb __0, Image __result)
	{
		if (__instance == null || __result == null)
		{
			return;
		}

		try
		{
			WoundViewAttacher.ApplyDynamicLimbImage(__instance, __result, __0 != null ? __0.body : null);
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("wound preview");
		}
	}
}
