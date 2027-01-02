using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// These buildings survive rupture. Consume a restored threshold before Update or rendering can
/// injure a returning player. On a live hit run the native effect once even outside the host camera.
/// </summary>
[HarmonyPatch(typeof(PusSackScript), "OnWillRenderObject")]
internal static class BuildingRupture
{
	private static readonly AccessTools.FieldRef<ColdPuffScript, BuildingEntity> ColdBuilding =
		AccessTools.FieldRefAccess<ColdPuffScript, BuildingEntity>("build");
	private static readonly AccessTools.FieldRef<PusSackScript, BuildingEntity> SackBuilding =
		AccessTools.FieldRefAccess<PusSackScript, BuildingEntity>("build");
	private static readonly AccessTools.FieldRef<PusSackScript, bool> Broke =
		AccessTools.FieldRefAccess<PusSackScript, bool>("broke");
	private static readonly Lazy<Action<PusSackScript>> Burst = new(() =>
		AccessTools.MethodDelegate<Action<PusSackScript>>(AccessTools.Method(typeof(PusSackScript), "OnWillRenderObject")));

	internal static void Apply(BuildingEntity building)
	{
		var restoring = CallContext.IsWithin(CallContext.Origin.WorldSnapshot);
		if (building.TryGetComponent<ColdPuffScript>(out var puff) && !puff.blown)
		{
			// Health can arrive before either native Start, particularly in a disabled chunk.
			building.skipDescriptionSet = true;
			if (restoring)
			{
				puff.blown = true;
				building.description = Locale.GetBuilding("coldpuffdsc2");
				building.GetComponent<SpriteRenderer>().sprite = puff.openSprite;
			}
			else
			{
				ColdBuilding(puff) = building;
				puff.Blow();
			}
		}
		if (building.health < 140f && building.TryGetComponent<PusSackScript>(out var sack) && !Broke(sack))
		{
			if (restoring)
			{
				Broke(sack) = true;
				building.GetComponent<SpriteRenderer>().sprite = sack.breakSprite;
			}
			else
			{
				SackBuilding(sack) = building;
				Burst.Value(sack);
			}
		}
	}

	internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var setter = AccessTools.Method(typeof(FluidManager), nameof(FluidManager.SetLiquid), [typeof(Vector2), typeof(byte)]);
		var write = code.Single(instruction => instruction.Calls(setter));
		write.opcode = OpCodes.Call;
		write.operand = AccessTools.Method(typeof(BuildingRupture), nameof(WriteLiquid));
		return code;
	}

	private static void WriteLiquid(FluidManager manager, Vector2 point, byte liquid)
	{
		if (PatchBridge.Impl is not { IsSessionActive: true, IsHostMode: false })
		{
			manager.SetLiquid(point, liquid);
		}
	}
}
