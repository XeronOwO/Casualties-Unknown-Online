using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Persistence;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Captures and reconciles stock generated geysers independently of the native placement roll.</summary>
internal static class GeneratedGeyserLayout
{
	private const string PrefabName = "geyser";
	private const float MatchDistanceSquared = 0.0001f;
	private static readonly AccessTools.FieldRef<GeyserScript, Vector2> OriginalPosition =
		AccessTools.FieldRefAccess<GeyserScript, Vector2>("origPos");

	internal static IReadOnlyList<SaveGeneratedGeyserPlacement> Capture() =>
		[.. Scan().Select(geyser => geyser.Placement)];

	internal static bool Apply(IReadOnlyList<SaveGeneratedGeyserPlacement> saved, ILogger log)
	{
		var world = WorldGeneration.world;
		if (world == null || saved.Any(position => !IsInWorld(world, position))) // Unity object — ==
		{
			log.LogWarning("[SaveFacts] the generated geyser layout has no live layer or contains an out-of-bounds placement.");
			return false;
		}

		var local = Scan();
		var unclaimed = new HashSet<NativeGeyser>(local);
		var missing = new List<SaveGeneratedGeyserPlacement>();
		foreach (var placement in saved)
		{
			var match = local.FirstOrDefault(geyser => unclaimed.Contains(geyser) && IsMatch(placement, geyser.Placement));
			if (match is null)
			{
				missing.Add(placement);
			}
			else
			{
				unclaimed.Remove(match);
			}
		}

		if (missing.Count > 0 && !TryPlaceMissing(world, missing, log))
		{
			return false;
		}

		foreach (var geyser in unclaimed)
		{
			GeyserStateTable.MarkRemoved(geyser.Spout);
			geyser.Building.gameObject.SetActive(false);
			Object.Destroy(geyser.Building.gameObject);
		}

		log.LogInformation("[SaveFacts] restored the generated geyser layout: {Total} seats, {Added} created, {Removed} surplus removed.",
			saved.Count, missing.Count, unclaimed.Count);
		return true;
	}

	private static List<NativeGeyser> Scan()
	{
		var result = new List<NativeGeyser>();
		foreach (var spout in Object.FindObjectsOfType<GeyserScript>(true))
		{
			if (GeyserStateTable.WasRemoved(spout) || spout.transform.parent == null // Unity object — ==
				|| !spout.transform.parent.TryGetComponent<BuildingEntity>(out var building)
				|| building.gameObject.name != PrefabName + "(Clone)" || building.id != PrefabName
				|| RuntimeEntityCreation.TryReadOnEntityOf(spout, out _))
			{
				continue;
			}

			var position = GeyserStateTable.HasStarted(spout) ? OriginalPosition(spout) : (Vector2)building.transform.position;
			var seat = building.blockPlacedOn;
			result.Add(new NativeGeyser(spout, building, new SaveGeneratedGeyserPlacement(position.x, position.y, seat.x, seat.y)));
		}
		return result;
	}

	private static bool IsInWorld(WorldGeneration world, SaveGeneratedGeyserPlacement position) =>
		Math.Abs(position.X) < world.halfWidth && Math.Abs(position.Y) < world.halfHeight
		&& (uint)position.SupportX < world.width && (uint)position.SupportY < world.height;

	private static bool IsMatch(SaveGeneratedGeyserPlacement saved, SaveGeneratedGeyserPlacement live) =>
		saved.SupportX == live.SupportX && saved.SupportY == live.SupportY
		&& (new Vector2(saved.X - live.X, saved.Y - live.Y)).sqrMagnitude <= MatchDistanceSquared;

	private static bool TryPlaceMissing(WorldGeneration world, List<SaveGeneratedGeyserPlacement> missing, ILogger log)
	{
		var prefab = Resources.Load<GameObject>(PrefabName);
		if (prefab == null || !prefab.TryGetComponent<BuildingEntity>(out _) || prefab.GetComponentInChildren<GeyserScript>(true) == null) // Unity objects — ==
		{
			log.LogWarning("[SaveFacts] the native geyser prefab could not be loaded for {Count} saved placements.", missing.Count);
			return false;
		}

		var created = new List<GameObject>(missing.Count);
		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		try
		{
			foreach (var placement in missing)
			{
				var root = Object.Instantiate(prefab, new Vector3(placement.X, placement.Y, 0f), prefab.transform.rotation);
				created.Add(root);
				root.AddComponent<SpawnReplayMarker>();
				BindSeat(world, root.GetComponent<BuildingEntity>(), new Vector2Int(placement.SupportX, placement.SupportY));
			}
		}
		catch
		{
			foreach (var root in created)
			{
				Object.Destroy(root);
			}
			throw;
		}
		return true;
	}

	internal static void BindSeat(WorldGeneration world, BuildingEntity building, Vector2Int seat)
	{
		building.blockPlacedOn = seat;
		var x = seat.x / WorldGeneration.CHUNKSIZE;
		var y = seat.y / WorldGeneration.CHUNKSIZE;
		if (building.requireGround && world.ChunkUpdated is { } updates
			&& (uint)x < (uint)updates.GetLength(0) && (uint)y < (uint)updates.GetLength(1))
		{
			updates[x, y]?.AddListener(building.CheckSeating);
		}
	}

	private sealed record NativeGeyser(GeyserScript Spout, BuildingEntity Building, SaveGeneratedGeyserPlacement Placement);
}
