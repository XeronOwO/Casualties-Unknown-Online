using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>Resolve the native draw at its original place in FinishWorldGeneration, before light, fog and liquid cleanup.</summary>
[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.ApplyLayerModifiers))]
internal static class LayerModifierApplyPatch
{
	internal static Action<string>? Log;
	internal static Func<bool>? IsModifierAuthority;
	internal static Func<int, byte[], (int Index, byte[]? State)>? ResolveGuestDraw;
	internal static byte[]? LastInitializationState { get; private set; }
	private static int _picked = -1;

	internal static void Reset()
	{
		_picked = -1;
		LastInitializationState = null;
	}

	private static void Prefix()
	{
		// Both sides draw from the same generation segment even if the fade took different frame counts.
		if (WorldGenRandomIsolation.LastSegmentStart is { } start)
		{
			Random.state = start;
		}

		Reset();
	}

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
	{
		var code = instructions.ToList();
		var initialize = AccessTools.Method(typeof(LayerModifier), nameof(LayerModifier.Initialize));
		var draw = code.FindIndex(op => op.Calls(initialize)) - 2;
		var miss = code.FindIndex(op => op.opcode == OpCodes.Bge_Un || op.opcode == OpCodes.Bge_Un_S);
		if (miss < 0 || draw <= miss || code[draw].opcode != OpCodes.Ldloc_0 || code[draw + 1].opcode != OpCodes.Ldarg_0
			|| code[^1].opcode != OpCodes.Ret || !code[^1].labels.Contains((Label)code[miss].operand)
			|| code.Count(op => op.Calls(initialize)) != 1)
		{
			throw new InvalidOperationException("Unexpected native layer modifier draw or initialization.");
		}

		// Local 0 holds the result of all three PickRandom branches. The failed chance also takes
		// this path with a null candidate. Keep the native Initialize, activation and banner intact.
		var done = (Label)code[miss].operand;
		var resolve = generator.DefineLabel();
		code[miss].operand = resolve;
		code[miss].opcode = OpCodes.Bge_Un;
		code[draw].labels.Add(resolve);
		code.InsertRange(draw + 1, [
			new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LayerModifierApplyPatch), nameof(Resolve))),
			new CodeInstruction(OpCodes.Stloc_0), new CodeInstruction(OpCodes.Ldloc_0),
			new CodeInstruction(OpCodes.Brfalse, done), new CodeInstruction(OpCodes.Ldloc_0),
		]);
		code.InsertRange(0, [new CodeInstruction(OpCodes.Ldnull), new CodeInstruction(OpCodes.Stloc_0)]);
		return code;
	}

	private static LayerModifier? Resolve(LayerModifier? candidate)
	{
		_picked = candidate?.modifierIndex ?? -1;
		LastInitializationState = RandomStateSerializer.Serialize(Random.state);
		if (IsModifierAuthority?.Invoke() != false || ResolveGuestDraw is null)
		{
			return candidate;
		}

		var choice = ResolveGuestDraw(_picked, LastInitializationState);
		_picked = choice.Index;
		if (choice.State is { } state)
		{
			Random.state = RandomStateSerializer.Deserialize(state);
			LastInitializationState = state;
		}
		return _picked < 0 ? null : LayerModifier.availableModifiers[_picked];
	}

	private static void Postfix(WorldGeneration __instance) =>
		Log?.Invoke($"[LayerMod] picked={_picked} depth={__instance.biomeDepth} merc={__instance.isMercRun} initialize={BitConverter.ToString(LastInitializationState ?? [])}");
}
