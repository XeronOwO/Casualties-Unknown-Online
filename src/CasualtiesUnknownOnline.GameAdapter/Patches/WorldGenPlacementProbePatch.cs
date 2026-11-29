using System;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Compares native distribution calls when an acceptance run enables placement tracing.
/// The trap branch uses the local body's height as the upper bound for its candidates.
/// Accepted candidates consume additional random draws for placement offsets, rotation and flips.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.DistributeEntities))]
internal static class WorldGenPlacementProbePatch
{
	private static void Prefix(WorldGeneration __instance, GameObject basObj, bool isTrap, out string? __state)
	{
		__state = null;
		if (!WorldGenRandomIsolation.IsActive || !AppContext.TryGetSwitch("CUO.TraceWorldPlacement", out var enabled) || !enabled)
		{
			return;
		}

		var camera = PlayerCamera.main;
		var body = camera != null ? camera.body : null;
		var bodyY = body != null ? body.transform.position.y : float.NaN;
		var prefab = basObj != null ? basObj.name : "missing";
		__state = $"depth={__instance.biomeDepth} prefab={prefab} trap={isTrap} bodyY={bodyY:F3} before={RandomFingerprint()}";
	}

	private static void Postfix(string? __state)
	{
		if (__state is not null)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceProbe] {__state} after={RandomFingerprint()}");
		}
	}

	private static string RandomFingerprint() => BitConverter.ToString(RandomStateSerializer.Serialize(Random.state));
}
