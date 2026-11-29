using System;
using System.Collections.Generic;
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
	private static bool _traceQueries;

	private static void Prefix(WorldGeneration __instance, GameObject basObj, bool isTrap, out string? __state)
	{
		__state = null;
		_traceQueries = false;
		if (!WorldGenRandomIsolation.IsActive || !AppContext.TryGetSwitch("CUO.TraceWorldPlacement", out var enabled) || !enabled)
		{
			return;
		}

		var camera = PlayerCamera.main;
		var body = camera != null ? camera.body : null;
		var bodyY = body != null ? body.transform.position.y : float.NaN;
		var prefab = basObj != null ? basObj.name : "missing";
		var tracedPrefab = AppDomain.CurrentDomain.GetData("CUO.TraceWorldPlacementPrefab") as string ?? "spikestabber";
		_traceQueries = __instance.biomeDepth == 1 && prefab == tracedPrefab;
		__state = $"depth={__instance.biomeDepth} prefab={prefab} trap={isTrap} bodyY={bodyY:R} before={RandomFingerprint()}";
	}

	private static void Postfix(string? __state)
	{
		_traceQueries = false;
		if (__state is not null)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceProbe] {__state} after={RandomFingerprint()}");
		}
	}

	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		var overlap = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.OverlapPoint), [typeof(Vector2), typeof(int)]);
		var raycast = AccessTools.Method(typeof(Physics2D), nameof(Physics2D.Raycast), [typeof(Vector2), typeof(Vector2), typeof(float), typeof(int)]);
		var traceOverlap = AccessTools.Method(typeof(WorldGenPlacementProbePatch), nameof(TraceOverlap));
		var traceRaycast = AccessTools.Method(typeof(WorldGenPlacementProbePatch), nameof(TraceRaycast));
		foreach (var instruction in instructions)
		{
			if (instruction.Calls(overlap))
			{
				instruction.operand = traceOverlap;
			}
			else if (instruction.Calls(raycast))
			{
				instruction.operand = traceRaycast;
			}

			yield return instruction;
		}
	}

	private static Collider2D TraceOverlap(Vector2 point, int mask)
	{
		var collider = Physics2D.OverlapPoint(point, mask);
		if (_traceQueries)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceQuery] overlap ({point.x:R},{point.y:R}) {ColliderName(collider)}");
		}

		return collider;
	}

	private static RaycastHit2D TraceRaycast(Vector2 point, Vector2 direction, float distance, int mask)
	{
		var hit = Physics2D.Raycast(point, direction, distance, mask);
		if (_traceQueries)
		{
			WorldGenRandomIsolation.Log?.Invoke($"[PlaceQuery] ray ({point.x:R},{point.y:R}) hit=({hit.point.x:R},{hit.point.y:R}) {ColliderName(hit.collider)}");
		}

		return hit;
	}

	private static string ColliderName(Collider2D collider) => collider != null ? collider.gameObject.name : "miss";

	private static string RandomFingerprint() => BitConverter.ToString(RandomStateSerializer.Serialize(Random.state));
}
