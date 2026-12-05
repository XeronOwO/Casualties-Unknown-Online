using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

[HarmonyPatch(typeof(DrillPod), "Update")]
internal static class DrillPodUpdatePatch
{
	private static readonly AccessTools.FieldRef<DrillPod, bool> IsWorking = AccessTools.FieldRefAccess<DrillPod, bool>("working");

	// Only a working pod can write doPod. Block that update before a second trigger can overwrite a running descent.
	private static bool Prefix(DrillPod __instance) => !IsWorking(__instance) || (PatchBridge.LayerAdvance?.CanTickOrdinaryPod() ?? true);

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var code = instructions.ToList();
		var start = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.StartCoroutine), [typeof(string), typeof(object)]);
		var sites = code.Where(instruction => instruction.Calls(start)).ToArray();
		if (sites.Length != 1)
		{
			throw new InvalidOperationException("The native drill pod's descent call changed.");
		}

		var call = sites[0];
		var loadPod = new CodeInstruction(OpCodes.Ldarg_0);
		loadPod.labels.AddRange(call.labels);
		call.labels.Clear();
		code.Insert(code.IndexOf(call), loadPod);
		call.opcode = OpCodes.Call;
		call.operand = AccessTools.Method(typeof(DrillPodUpdatePatch), nameof(StartDescent));
		return code;
	}

	// Native Update owns working, position, crouch timing and the arrival flag. Keep its exact producer
	// through this call instead of trying to recover its identity from the rider's position at the sink.
	private static Coroutine? StartDescent(WorldGeneration world, string method, object argument, DrillPod pod) =>
		(PatchBridge.LayerAdvance?.SuppressLocalPodDescent(pod) ?? false) ? null : world.StartCoroutine(method, argument);
}
