using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Character;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Observe each native stain directly. Only its owner produces the drip and stain.</summary>
[HarmonyPatch(typeof(BleedParticle), "Update")]
internal static class BleedParticleWorldBloodPatch
{
	private static bool Prefix(BleedParticle __instance)
	{
		var body = __instance.GetComponentInParent<Body>();
		return body == null || body.GetComponent<RemoteBodyDriver>() == null;
	}

	internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var tint = AccessTools.PropertySetter(typeof(SpriteRenderer), nameof(SpriteRenderer.color));
		var report = AccessTools.Method(typeof(BleedParticleWorldBloodPatch), nameof(Apply));
		var ground = AccessTools.Field(typeof(BleedParticle), "groundBleed");
		var wall = AccessTools.Field(typeof(BleedParticle), "wallBleed");
		bool? surface = null;
		var seen = 0;
		foreach (var op in instructions)
		{
			if (op.LoadsField(ground))
			{
				surface = true;
			}
			else if (op.LoadsField(wall))
			{
				surface = false;
			}
			if (surface.HasValue && op.Calls(tint))
			{
				var flag = surface.Value ? 1 : 2;
				if ((seen & flag) != 0)
				{
					throw new InvalidOperationException("Ambiguous native blood stain branch.");
				}
				seen |= flag;
				yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(op);
				yield return new CodeInstruction(surface.Value ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);
				yield return new CodeInstruction(OpCodes.Call, report).MoveBlocksFrom(op);
				surface = null;
				continue;
			}
			yield return op;
		}
		if (seen != 3)
		{
			throw new InvalidOperationException("Missing ground or wall stain in BleedParticle.Update.");
		}
	}

	private static void Apply(SpriteRenderer decal, Color color, BleedParticle source, bool ground)
	{
		decal.color = color;
		if (!source.vomit && source.GetComponentInParent<Body>() is { } body)
		{
			PatchBridge.Impl?.OnWorldBloodSpawn(body, decal, ground);
		}
	}
}
