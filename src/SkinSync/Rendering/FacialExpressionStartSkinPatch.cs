// Adapted from SkinSync v1.2.14. See ../LICENSE.
#nullable disable
using System;
using HarmonyLib;

namespace SkinSyncMod.Patches;

[HarmonyPatch(typeof(FacialExpression), "Start")]
public static class FacialExpressionStartSkinPatch
{

	[HarmonyPostfix]
	[HarmonyPriority(Priority.Last)]
	public static void Postfix(FacialExpression __instance)
	{
		if (__instance == null)
		{
			return;
		}

		try
		{
			if (SkinApplier.ReapplyFaceIfNeeded(__instance))
			{
				return;
			}
		}
		catch (Exception)
		{
			SkinDiagnostics.Warn("BleedParticleColorPatch");
		}
	}
}
