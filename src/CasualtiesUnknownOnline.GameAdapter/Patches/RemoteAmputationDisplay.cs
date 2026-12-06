using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>The native saw still owns input, feedback and completion. A remote operator's
/// chart is not the body that can receive the saw's irreversible effects.</summary>
internal static class RemoteAmputationDisplay
{
	private static readonly ConditionalWeakTable<AmputationMinigame, Sample> Samples = new();

	internal static IEnumerable<CodeInstruction> SeparateDisplayFromTreatment(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
	{
		var code = instructions.ToList();
		var dismember = AccessTools.Method(typeof(Limb), nameof(Limb.Dismember));
		var end = AccessTools.Method(typeof(MinigameBase), nameof(MinigameBase.EndMinigame));
		var game = AccessTools.PropertyGetter(typeof(Minigame), "game");
		var limb = AccessTools.Field(typeof(AmputationMinigame), "limb");
		var adrenaline = AccessTools.Field(typeof(Body), nameof(Body.adrenaline));
		var terminal = UniqueIndex(code, row => row.Calls(dismember));
		var close = UniqueIndex(code, row => row.Calls(end));
		var operatorResponse = UniqueIndex(code, row => row.StoresField(adrenaline));
		var finish = UniqueIndex(code, row => row.opcode == OpCodes.Ret);
		if (terminal < 2 || close <= terminal || operatorResponse <= close || finish <= operatorResponse + 1
			|| code[terminal - 2].opcode != OpCodes.Ldarg_0 || !code[terminal - 1].LoadsField(limb)
			|| !code[close - 1].Calls(game)
			|| code[operatorResponse + 1].opcode != OpCodes.Ldarg_0 || !code[operatorResponse + 2].LoadsField(limb)
			|| code.Any(row => row.blocks.Count != 0))
		{
			throw new InvalidOperationException("The native amputation update no longer separates the limb effects and saw presentation.");
		}

		Guard(code, operatorResponse + 1, finish, nameof(RecordDisplayWound), generator);
		Guard(code, terminal - 2, close - 1, nameof(RecordDisplayTerminal), generator);
		return code;
	}

	internal static void Track(AmputationMinigame saw) => _ = Samples.GetValue(saw, _ => new Sample());

	internal static float Exposure(AmputationMinigame saw) => Samples.TryGetValue(saw, out var sample) ? sample.Exposure : 0f;

	internal static bool TryReadTerminal(AmputationMinigame saw, out float before, out float after)
	{
		if (Samples.TryGetValue(saw, out var sample) && sample.BeforeTerminal is { } beforeTerminal)
		{
			before = beforeTerminal;
			after = sample.Exposure;
			return true;
		}

		before = after = 0f;
		return false;
	}

	private static bool RecordDisplayTerminal(AmputationMinigame saw)
	{
		if (!Samples.TryGetValue(saw, out var sample))
		{
			return false;
		}

		sample.BeforeTerminal ??= sample.Exposure;
		return true;
	}

	private static bool RecordDisplayWound(AmputationMinigame saw)
	{
		if (!Samples.TryGetValue(saw, out var sample))
		{
			return false;
		}

		// Reached only after the native Update's own cutting predicate. Unlike fixed-step
		// progress, this is the render-time dose the native limb expressions use.
		sample.Exposure += Mathf.Abs(MinigameBase.main.handVelocity.x) * Time.deltaTime;
		return true;
	}

	private static int UniqueIndex(List<CodeInstruction> code, Predicate<CodeInstruction> match)
	{
		var first = code.FindIndex(match);
		return first == code.FindLastIndex(match) ? first : -1;
	}

	private static void Guard(List<CodeInstruction> code, int start, int skipTo, string condition, ILGenerator generator)
	{
		var target = generator.DefineLabel();
		code[skipTo].labels.Add(target);
		var entry = new CodeInstruction(OpCodes.Ldarg_0);
		entry.labels.AddRange(code[start].labels);
		code[start].labels.Clear();
		code.InsertRange(start, [entry, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RemoteAmputationDisplay), condition)),
			new CodeInstruction(OpCodes.Brtrue, target)]);
	}

	private sealed class Sample
	{
		internal float Exposure;
		internal float? BeforeTerminal;
	}
}
