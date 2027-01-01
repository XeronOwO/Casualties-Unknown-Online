using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Only the two native random draws use a filtered view. Keep the live
/// registry intact for explicit fills, stored mixtures and consumption.
/// </summary>
internal static class RandomLootLiquidPatch
{
	[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeMiniBarrels))]
	internal static class MiniBarrelLiquidsPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator) =>
			UseLootPool(instructions, generator, 2);
	}

	[HarmonyPatch(typeof(NonDescriptCan), "Start")]
	internal static class CanLiquidsPatch
	{
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator) =>
			UseLootPool(instructions, generator, 1);
	}

	private static Dictionary<string, LiquidType> Pool() =>
		PatchBridge.ModContent?.NaturalLootLiquids() ?? Liquids.Registry;

	private static IEnumerable<CodeInstruction> UseLootPool(IEnumerable<CodeInstruction> instructions,
		ILGenerator generator, int expected)
	{
		var registry = AccessTools.Field(typeof(Liquids), nameof(Liquids.Registry));
		var local = generator.DeclareLocal(registry.FieldType);
		// Both count and lookup must see the same ordered choices. Keep the
		// native number of draws, amount rolls and can danger list intact.
		yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RandomLootLiquidPatch), nameof(Pool)));
		yield return new CodeInstruction(OpCodes.Stloc, local);
		var reads = 0;
		foreach (var instruction in instructions)
		{
			if (instruction.LoadsField(registry))
			{
				instruction.opcode = OpCodes.Ldloc;
				instruction.operand = local;
				reads++;
			}
			yield return instruction;
		}

		if (reads != expected)
		{
			throw new InvalidOperationException($"Expected {expected} liquid registry reads in the loot draw, found {reads}.");
		}
	}
}
