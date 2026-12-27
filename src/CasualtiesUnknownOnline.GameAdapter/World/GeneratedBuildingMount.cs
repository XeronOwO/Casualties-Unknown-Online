using System.Runtime.CompilerServices;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Stock mounts captured before their rigidbodies can move.</summary>
internal static class GeneratedBuildingMount
{
	// DistributeEntities places a bear trap one unit above the surface and samples half a unit into it.
	internal static Vector2Int BearTrapSeat(WorldGeneration world, Vector2 position) =>
		world.WorldToBlockPos(position + Vector2.down * 1.5f);

	private sealed record Anchor(Vector2 Position);

	private static readonly ConditionalWeakTable<BuildingEntity, Anchor> Anchors = [];

	internal static bool IsMountedPrefab(string id) => id is "fan" or "laserdrone" or "drillpod";
	internal static bool HasStablePlacement(BuildingEntity building) =>
		!string.IsNullOrEmpty(building.id) && (IsMountedPrefab(building.id) || building.id == "sawblade"
			|| building.TryGetComponent<Openable>(out _) || building.specialShatter
			|| (building.requireGround && !building.animal));

	// GenerationFinished applies the prefab's height offset immediately before SetUpEffects.
	// Start can run earlier, and several effects animate the transform from the next tick on.
	internal static void BindCrystal(CrystalBehaviour crystal)
	{
		if (crystal.TryGetComponent<BuildingEntity>(out var building))
		{
			Anchors.Remove(building);
			Anchors.Add(building, new Anchor(crystal.transform.position));
		}
	}

	internal static Vector2 PositionOf(BuildingEntity building) =>
		Anchors.GetValue(building, component => new Anchor(component.transform.position)).Position;

	internal static void BindSupport(WorldGeneration world, BuildingEntity building)
	{
		// The offsets are the native distribution height plus the support ray's 0.5-unit depth.
		var supportDepth = building.id switch { "laserdrone" => 2.5f, "drillpod" => 0.5f, _ => 1.125f };
		var position = (Vector2)building.transform.position;
		NativeBuildingSeat.Bind(world, building, world.WorldToBlockPos(position + Vector2.down * supportDepth));
	}
}
