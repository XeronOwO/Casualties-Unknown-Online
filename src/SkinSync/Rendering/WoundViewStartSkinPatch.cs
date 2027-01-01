// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using HarmonyLib;

namespace SkinSyncMod.Patches;

/// <summary>在 WoundView.Start 重置物种头图后强制重涂自定义伤势贴图与彩色肌肉层，防止首次激活面板时覆盖官方钩子预涂装结果。</summary>
[HarmonyPatch(typeof(WoundView), "Start")]
public static class WoundViewStartSkinPatch
{

	[HarmonyPostfix]
	[HarmonyPriority(Priority.Last)]
	public static void Postfix(WoundView __instance)
	{
		if (__instance == null)
		{
			return;
		}

		try
		{
			WoundViewAttacher.OnTargetApplied(__instance, __instance.body);
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("wound preview");
		}
	}
}
