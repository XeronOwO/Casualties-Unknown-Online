using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// The game uses savePanel.activeSelf both to display the choices and to remember a local
/// arrival. The shared panel can already be open for a late host and is never open for a guest.
/// Keep Update's native arrival and departure logic, but let it read and write its own bit.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), "Update")]
internal static class WorldGenerationPanelVisibilityPatch
{
	private static (WorldGeneration World, Body Body, int Depth)? _arrival;

	internal static void Reset() => _arrival = null;

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var panel = AccessTools.Field(typeof(WorldGeneration), nameof(WorldGeneration.savePanel));
		var read = AccessTools.PropertyGetter(typeof(GameObject), nameof(GameObject.activeSelf));
		var write = AccessTools.Method(typeof(GameObject), nameof(GameObject.SetActive));
		var reads = 0;
		var writes = 0;
		for (var i = 0; i + 2 < code.Count; i++)
		{
			if (!code[i].LoadsField(panel))
			{
				continue;
			}

			var reading = code[i + 1].Calls(read);
			if (reading)
			{
				reads++;
			}
			else if ((code[i + 1].opcode == OpCodes.Ldc_I4_0 || code[i + 1].opcode == OpCodes.Ldc_I4_1) && code[i + 2].Calls(write))
			{
				writes++;
			}
			else
			{
				continue;
			}

			// Leave the world instance on the stack instead of loading its panel. Preserve labels.
			code[i].opcode = OpCodes.Nop;
			code[i].operand = null;
			var call = code[i + (reading ? 1 : 2)];
			call.opcode = OpCodes.Call;
			call.operand = AccessTools.Method(typeof(WorldGenerationPanelVisibilityPatch), reading ? nameof(NativePanelActive) : nameof(SetNativePanelActive));
		}

		if (reads != 2 || writes != 2)
		{
			throw new InvalidOperationException($"The native layer panel changed: {reads} reads, {writes} writes.");
		}

		return code;
	}

	private static bool ControlsPanel(WorldGeneration world) =>
		PatchBridge.LayerPanel?.ControlsLayerPanelVisibility == true && world == WorldGeneration.world;

	private static bool NativePanelActive(WorldGeneration world)
	{
		if (!ControlsPanel(world))
		{
			return world.savePanel.activeSelf;
		}

		// WorldGeneration.body is PlayerCamera.main.body, not the remote bodies the panel counts.
		var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
		if (body == null)
		{
			Reset();
			return world.savePanel.activeSelf;
		}

		return LocalArrival(world, body, null) ?? world.savePanel.activeSelf;
	}

	private static void SetNativePanelActive(WorldGeneration world, bool active)
	{
		if (!ControlsPanel(world))
		{
			world.savePanel.SetActive(active);
			return;
		}

		// Both native SetActive calls follow the world's own body and regeneration checks.
		LocalArrival(world, PlayerCamera.main.body, active);
	}

	// Null means to read the actual panel, as before, outside the ordinary layer's local trigger.
	private static bool? LocalArrival(WorldGeneration world, Body body, bool? write)
	{
		if (!world.worldExists || world.generatingWorld || !body.alive || world.biomeDepth >= 9
			|| world.biomeOverride == WorldGeneration.OverrideSceneType.Tutorial)
		{
			Reset();
			return null;
		}

		if (write is { } active)
		{
			_arrival = active ? (world, body, world.biomeDepth) : null;
		}
		else if (_arrival is { } arrived && (!ReferenceEquals(arrived.World, world) || !ReferenceEquals(arrived.Body, body) || arrived.Depth != world.biomeDepth))
		{
			Reset();
		}

		return _arrival.HasValue;
	}
}
