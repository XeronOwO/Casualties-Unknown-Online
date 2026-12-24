using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityApp = UnityEngine.Application;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>Only the dedicated command case installs these reads in its own staging process.</summary>
internal static class WorldDebugInput
{
	internal static string Copied { get; private set; } = "";

	private static Action? _restore;

	internal static void Reset()
	{
		_restore?.Invoke();
		_restore = null;
	}

	internal static void Install(Harmony harmony, object display)
	{
		var readout = display.GetType();
		var craft = Type.GetType(
			"CasualtiesUnknownOnline.GameAdapter.Patches.PlayerCameraHandleInputPatch, CasualtiesUnknownOnline.GameAdapter", true);
		Copied = "";
		// Keep the desktop clipboard outside the exercise. Install the sink before staging any key.
		Reset();
		var sink = AccessTools.Property(readout, "Copy");
		var real = sink.GetValue(display);
		sink.SetValue(display, new Action<string>(command => Copied = command));
		_restore = () => sink.SetValue(display, real);
		harmony.Patch(AccessTools.Method(readout, "Update"),
			transpiler: new HarmonyMethod(typeof(WorldDebugInput), nameof(Reads)));
		harmony.Patch(AccessTools.Method(craft, "AllowCraft"),
			transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(InputQueryPatches.TranspileKeyReads)));
	}

	private static IEnumerable<CodeInstruction> Reads(IEnumerable<CodeInstruction> instructions)
	{
		var focused = AccessTools.PropertyGetter(typeof(UnityApp), nameof(UnityApp.isFocused));
		foreach (var op in InputQueryPatches.TranspileKeyReads(instructions))
		{
			if (op.Calls(focused))
			{
				op.opcode = OpCodes.Ldc_I4_1;
				op.operand = null;
			}

			yield return op;
		}
	}
}
