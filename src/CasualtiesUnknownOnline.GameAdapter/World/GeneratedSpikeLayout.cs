using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Persistence;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Reconciles the generated stock spike roots before their spent states are replayed.</summary>
internal static class GeneratedSpikeLayout
{
	private const string PrefabName = "spikestabber";

	internal static IReadOnlyList<SaveGeneratedSpikePlacement> Capture() => [.. Scan().Select(PlacementOf)];

	internal static bool Apply(IReadOnlyList<SaveGeneratedSpikePlacement> saved, ILogger log)
	{
		var world = WorldGeneration.world;
		if (world == null || saved.Any(placement => Math.Abs(placement.X) >= world.halfWidth
			|| Math.Abs(placement.Y) >= world.halfHeight || (uint)placement.SupportX >= world.width
			|| (uint)placement.SupportY >= world.height)) // Unity object — ==
		{
			log.LogWarning("[SaveFacts] the generated spike layout has no live layer or contains an out-of-bounds placement.");
			return false;
		}

		var surplus = Scan().Select(spike => (Spike: spike, Placement: PlacementOf(spike))).ToList();
		var missing = new List<SaveGeneratedSpikePlacement>();
		foreach (var placement in saved)
		{
			var index = surplus.FindIndex(spike => Matches(spike.Placement, placement));
			if (index < 0)
			{
				missing.Add(placement);
				continue;
			}

			surplus.RemoveAt(index);
		}

		using var scope = CallContext.Enter(CallContext.Origin.RemoteApply);
		if (missing.Count > 0 && !PlaceMissing(world, missing, log))
		{
			return false;
		}

		foreach (var (spike, _) in surplus)
		{
			spike.gameObject.SetActive(false);
			Object.Destroy(spike.gameObject);
		}

		log.LogInformation("[SaveFacts] restored the generated spike layout: {Total} seats, {Added} created, {Removed} surplus removed.",
			saved.Count, missing.Count, surplus.Count);
		return true;
	}

	private static IEnumerable<SpikeStabberScript> Scan()
	{
		foreach (var spike in Object.FindObjectsByType<SpikeStabberScript>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
		{
			if (spike.gameObject.name == PrefabName + "(Clone)" && spike.TryGetComponent<BuildingEntity>(out _)
				&& !RuntimeEntityCreation.TryReadOnEntityOf(spike, out _))
			{
				yield return spike;
			}
		}
	}

	private static SaveGeneratedSpikePlacement PlacementOf(SpikeStabberScript spike)
	{
		var root = spike.transform;
		var seat = spike.GetComponent<BuildingEntity>().blockPlacedOn;
		return new SaveGeneratedSpikePlacement(root.position.x, root.position.y, root.eulerAngles.z, seat.x, seat.y, TrapStateActions.IsSpikeSpent(spike));
	}

	private static bool Matches(SaveGeneratedSpikePlacement live, SaveGeneratedSpikePlacement saved) =>
		live.SupportX == saved.SupportX && live.SupportY == saved.SupportY && live.Spent == saved.Spent
		&& new Vector2(live.X - saved.X, live.Y - saved.Y).sqrMagnitude <= 0.0001f
		&& Mathf.Abs(Mathf.DeltaAngle(live.Rotation, saved.Rotation)) <= 0.01f;

	private static bool PlaceMissing(WorldGeneration world, List<SaveGeneratedSpikePlacement> missing, ILogger log)
	{
		var prefab = Resources.Load<GameObject>(PrefabName);
		if (prefab == null || !prefab.TryGetComponent<BuildingEntity>(out _) || !prefab.TryGetComponent<SpikeStabberScript>(out _)) // Unity object — ==
		{
			log.LogWarning("[SaveFacts] the stock spike prefab could not be loaded for {Count} saved placements.", missing.Count);
			return false;
		}

		var created = new List<GameObject>(missing.Count);
		try
		{
			foreach (var placement in missing)
			{
				var root = Object.Instantiate(prefab, new Vector3(placement.X, placement.Y, 0f), Quaternion.Euler(0f, 0f, placement.Rotation));
				created.Add(root);
				root.AddComponent<SpawnReplayMarker>();
				NativeBuildingSeat.Bind(world, root.GetComponent<BuildingEntity>(), new Vector2Int(placement.SupportX, placement.SupportY));
				if (placement.Spent)
				{
					TrapStateActions.RestoreSpentSpike(root.GetComponent<SpikeStabberScript>());
				}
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
}
