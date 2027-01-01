// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using HarmonyLib;

namespace SkinSyncMod.Patches;

/// <summary>在 WoundView.UpdateView 后检测观察目标变化并维持彩色肌肉伤势贴图显示。</summary>
[HarmonyPatch(typeof(WoundView), nameof(WoundView.UpdateView))]
public static class WoundViewUpdateSkinPatch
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
			SkinBodies.Track(__instance.body);
			WoundViewAttacher.OnUpdateView(__instance);
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("wound preview");
		}
	}
}
