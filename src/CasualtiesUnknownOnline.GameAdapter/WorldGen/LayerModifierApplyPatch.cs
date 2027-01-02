using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CasualtiesUnknownOnline.GameAdapter.Run;
using CasualtiesUnknownOnline.GameState.Domains.World;
using HarmonyLib;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Resolve the native draw at its original place in FinishWorldGeneration, before light, fog and liquid cleanup.</summary>
[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.ApplyLayerModifiers))]
internal static class LayerModifierApplyPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
	{
		var code = instructions.ToList();
		var initialize = AccessTools.Method(typeof(LayerModifier), nameof(LayerModifier.Initialize));
		var draw = code.FindIndex(op => op.Calls(initialize)) - 2;
		var miss = code.FindIndex(op => op.opcode == OpCodes.Bge_Un || op.opcode == OpCodes.Bge_Un_S);
		var filters = code.FindAll(op => op.operand is MethodInfo { Name: nameof(Enumerable.Where) } method
			&& method.DeclaringType == typeof(Enumerable));
		if (miss < 0 || draw <= miss || code[draw].opcode != OpCodes.Ldloc_0 || code[draw + 1].opcode != OpCodes.Ldarg_0
			|| code[^1].opcode != OpCodes.Ret || !code[^1].labels.Contains((Label)code[miss].operand)
			|| code.Count(op => op.Calls(initialize)) != 1 || filters.Count != 2)
		{
			throw new InvalidOperationException("Unexpected native layer modifier draw or initialization.");
		}

		// The first filter excludes early-layer modifiers, the second excludes Unchipped on merc runs.
		// Never change the shared modifier instances, even temporarily, during a draw.
		filters[0].operand = AccessTools.Method(typeof(LayerModifierApplyPatch), nameof(EarlyPool));

		// Local 0 holds the result of all three PickRandom branches. The failed chance also takes
		// this path with a null candidate. Keep the native Initialize, activation and banner intact.
		var done = (Label)code[miss].operand;
		var resolve = generator.DefineLabel();
		code[miss].operand = resolve;
		code[miss].opcode = OpCodes.Bge_Un;
		code[draw].labels.Add(resolve);
		code[draw + 2].opcode = OpCodes.Call;
		code[draw + 2].operand = AccessTools.Method(typeof(LayerModifierApplyPatch), nameof(ResolveAndInitialize));
		code.InsertRange(draw + 3, [
			new CodeInstruction(OpCodes.Stloc_0), new CodeInstruction(OpCodes.Ldloc_0),
			new CodeInstruction(OpCodes.Brfalse, done),
		]);
		code.InsertRange(0, [new CodeInstruction(OpCodes.Ldnull), new CodeInstruction(OpCodes.Stloc_0)]);
		return code;
	}

	private static IEnumerable<LayerModifier> EarlyPool(IEnumerable<LayerModifier> pool, Func<LayerModifier, bool> allowed) =>
		RunChallenges.Enabled(RunChallenges.MoreFogLayers)
			? pool.Where(modifier => modifier is FoggyModifier || allowed(modifier))
			: pool.Where(allowed);

	private static LayerModifier? ResolveAndInitialize(LayerModifier? candidate, WorldGeneration world)
	{
		if (!WorldGenRandomIsolation.IsActive || PatchBridge.WorldGen is not { } bridge)
		{
			candidate?.Initialize(world);
			return candidate;
		}

		var draw = bridge.ResolveModifierDraw(new(candidate?.modifierIndex ?? -1, RandomStateSerializer.Serialize(Random.state))
		{
			PreserveDryLiquids = candidate is DryModifier && DuneKeepsLiquids(PlayerCamera.main.body.charType),
		});
		Random.state = RandomStateSerializer.Deserialize(draw.InitializationState);
		if (draw.Index < 0)
		{
			return null;
		}

		var modifier = LayerModifier.availableModifiers[draw.Index];
		if (modifier is DryModifier)
		{
			ApplyDry(FluidManager.main.fluid, draw.PreserveDryLiquids);
		}
		else
		{
			modifier.Initialize(world);
		}
		return modifier;
	}

	// DryModifier.Initialize normally reads the local body. The fluid grid belongs to the whole layer.
	internal static bool DuneKeepsLiquids(int character) => character == 2;

	internal static void ApplyDry(byte[,] grid, bool preserve)
	{
		if (!preserve)
		{
			Array.Clear(grid, 0, grid.Length);
		}
	}
}
