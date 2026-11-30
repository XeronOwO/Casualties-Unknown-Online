using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Register the exact instances created by the native structure placer.</summary>
[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.GenerateEntityAtPos))]
internal static class GeneratedStructureBodiesPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var hold = AccessTools.Method(typeof(GeneratedStructureBodies), nameof(GeneratedStructureBodies.Hold));
		var instantiateCount = 0;
		foreach (var instruction in instructions)
		{
			yield return instruction;
			if (instruction.operand is MethodInfo method && method.DeclaringType == typeof(Object)
				&& method.Name == nameof(Object.Instantiate) && method.IsGenericMethod && method.ReturnType == typeof(GameObject))
			{
				instantiateCount++;
				yield return new CodeInstruction(OpCodes.Dup);
				yield return new CodeInstruction(OpCodes.Call, hold);
			}
		}

		if (instantiateCount != 1)
		{
			throw new InvalidOperationException($"Expected one structure instantiate call, found {instantiateCount}.");
		}
	}
}
