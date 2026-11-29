using System;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using HarmonyLib;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Placement probe for the restore's layout divergence. `WorldGenerateStructures`
/// (`WorldGeneration.cs:2618`) and `DistributeEntities` (`:1738`) choose their objects' positions from
/// the generation stream, but snap them through `Physics2D.Raycast` and `GetBlock`/`isSoil` checks,
/// which read the live scene. Two generations can therefore share every `[GenStream]` fingerprint and
/// still lay the same geyser set out metres apart (measured `.acceptance/continue-1`, 2026-11-29: both
/// generations 20 segments with segment 1 `063D77DB27CDD4B989D2EEDEDA201FB4` and 13-16 identical, and
/// the restore then read `98 live against 106 row(s)` with nearest refusals 18 to 86 m off). This logs
/// every placed entity while the isolation drives, so the two runs' lists can be compared row by row
/// before anything in the isolation itself is changed.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), "GenerateEntityAtPos")]
internal static class WorldGenPlacementProbePatch
{
	private static void Prefix(Vector2 pos, GameObject basObj)
	{
		if (!WorldGenRandomIsolation.IsActive || basObj == null)
		{
			return;
		}

		// Only the geyser family: the restore's layout divergence is read on those rows, and the full
		// entity list would bury them (a generation places hundreds of props).
		if (!basObj.name.Contains("geyser", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		WorldGenRandomIsolation.Log?.Invoke($"[PlaceProbe] {basObj.name} at ({pos.x:F2},{pos.y:F2})");
	}
}
