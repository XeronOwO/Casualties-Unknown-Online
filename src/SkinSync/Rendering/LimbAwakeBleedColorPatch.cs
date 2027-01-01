// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using HarmonyLib;

namespace SkinSyncMod.Patches;

/// <summary>在 Limb.Awake 后为已套皮肤角色的动态生成肢体设置自定义血色。</summary>
[HarmonyPatch(typeof(Limb), "Awake")]
public static class LimbAwakeBleedColorPatch
{

	[HarmonyPostfix]
	public static void Postfix(Limb __instance)
	{
		if (!BloodRenderConfig.Enabled || __instance == null)
		{
			return;
		}

		try
		{
			var character = BleedSpawnTranspiler.ResolveCharacter(__instance.transform);
			if (character != null)
			{
				BloodAttacher.ApplyToLimbByCharacter(__instance, character);
			}
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("limb blood color");
		}
	}
}
