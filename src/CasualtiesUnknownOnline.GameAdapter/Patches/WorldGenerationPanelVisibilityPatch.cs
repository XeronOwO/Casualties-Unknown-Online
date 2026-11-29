using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Leaves visibility to the session's panel pump during co-op. The game's Update otherwise
/// closes the panel each frame while the host's body is above the floor.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), "Update")]
internal static class WorldGenerationPanelVisibilityPatch
{
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var native = AccessTools.Method(typeof(GameObject), nameof(GameObject.SetActive));
		var conditional = AccessTools.Method(typeof(WorldGenerationPanelVisibilityPatch), nameof(SetNativePanelActive));
		foreach (var instruction in instructions)
		{
			if (instruction.Calls(native))
			{
				instruction.opcode = OpCodes.Call;
				instruction.operand = conditional;
			}

			yield return instruction;
		}
	}

	private static void SetNativePanelActive(GameObject panel, bool active)
	{
		var world = WorldGeneration.world;
		if (PatchBridge.LayerPanel?.ControlsLayerPanelVisibility != true || world == null || panel != world.savePanel) // Unity objects — ==
		{
			panel.SetActive(active);
		}
	}
}
