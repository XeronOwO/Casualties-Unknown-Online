using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>Stages the attack edge consumed by the native surface artwork prompt.</summary>
internal static class SurfaceEndingInput
{
	private static Harmony? _harmony;

	internal static void Press(bool merc)
	{
		if (_harmony is null)
		{
			var keyDown = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), [typeof(KeyCode)]);
			var promptOwner = merc ? nameof(WorldGeneration.MercEnding) : nameof(WorldGeneration.SurfaceBreachCutscene);
			var surfacePrompts = typeof(WorldGeneration).GetNestedTypes(BindingFlags.NonPublic)
				.SelectMany(type => AccessTools.GetDeclaredMethods(type))
				.Where(method => method.Name.StartsWith($"<{promptOwner}>b__", StringComparison.Ordinal)
					&& PatchProcessor.GetOriginalInstructions(method).Any(instruction => instruction.Calls(keyDown)))
				.ToArray();
			if (surfacePrompts.Length != 1)
			{
				throw new InvalidOperationException($"Expected one native surface artwork prompt, found {surfacePrompts.Length}.");
			}

			var harmony = new Harmony("CasualtiesUnknownOnline.Acceptance.SurfaceEndingInput");
			harmony.Patch(surfacePrompts[0], transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(InputQueryPatches.TranspileKeyReads)));
			_harmony = harmony;
		}

		VirtualInput.PressKey(KeyBinds.GetBind("attack"));
	}

	internal static void Release()
	{
		if (_harmony is null)
		{
			return;
		}

		VirtualInput.ReleaseKey(KeyBinds.GetBind("attack"));
		_harmony.UnpatchSelf();
		_harmony = null;
	}
}
