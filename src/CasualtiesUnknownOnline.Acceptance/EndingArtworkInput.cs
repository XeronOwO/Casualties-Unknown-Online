using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Acceptance;

/// <summary>Stages the attack edge consumed by a native ending's artwork prompt.</summary>
internal static class EndingArtworkInput
{
	private static Harmony? _harmony;

	internal static void Press(string endingCoroutine)
	{
		if (_harmony is null)
		{
			var keyDown = AccessTools.Method(typeof(Input), nameof(Input.GetKeyDown), [typeof(KeyCode)]);
			var prompts = typeof(WorldGeneration).GetNestedTypes(BindingFlags.NonPublic)
				.SelectMany(type => AccessTools.GetDeclaredMethods(type))
				.Where(method => method.Name.StartsWith($"<{endingCoroutine}>b__", StringComparison.Ordinal)
					&& PatchProcessor.GetOriginalInstructions(method).Any(instruction => instruction.Calls(keyDown)))
				.ToArray();
			if (prompts.Length != 1)
			{
				throw new InvalidOperationException($"Expected one artwork prompt in {endingCoroutine}, found {prompts.Length}.");
			}

			var harmony = new Harmony("CasualtiesUnknownOnline.Acceptance.EndingArtworkInput");
			harmony.Patch(prompts[0], transpiler: new HarmonyMethod(typeof(InputQueryPatches), nameof(InputQueryPatches.TranspileKeyReads)));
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
