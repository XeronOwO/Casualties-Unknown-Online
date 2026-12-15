using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>Keep the native eruption and random offset. Only the fluid authority writes the grid.</summary>
[HarmonyPatch(typeof(GeyserScript), "Update")]
internal static class GeyserFluidPatch
{
	internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var setter = AccessTools.Method(typeof(byte[,]), "Set");
		var write = code.Single(instruction => instruction.Calls(setter));
		write.opcode = OpCodes.Call;
		write.operand = AccessTools.Method(typeof(GeyserFluidPatch), nameof(WriteLiquid));
		return code;
	}

	internal static void WriteLiquid(byte[,] grid, int x, int y, byte liquid)
	{
		if (PatchBridge.Impl is { IsSessionActive: true, IsHostMode: false })
		{
			return;
		}

		// A top-edge vent can roll an offset outside the layer. Clamping it would fill the border.
		if ((uint)x < (uint)grid.GetLength(0) && (uint)y < (uint)grid.GetLength(1))
		{
			grid[x, y] = liquid;
		}
	}
}
