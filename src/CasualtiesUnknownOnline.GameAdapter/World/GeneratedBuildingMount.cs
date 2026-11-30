using System.Runtime.CompilerServices;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Stock mounts captured before their rigidbodies can move.</summary>
internal static class GeneratedBuildingMount
{
	private sealed record Anchor(Vector2 Position);

	private static readonly ConditionalWeakTable<BuildingEntity, Anchor> Anchors = new();

	internal static bool IsMountedPrefab(string id) => id is "fan" or "laserdrone";

	internal static Vector2 PositionOf(BuildingEntity building) =>
		Anchors.GetValue(building, component => new Anchor(component.transform.position)).Position;

	internal static void BindSupport(WorldGeneration world, BuildingEntity building)
	{
		// The offsets are the native distribution height plus the support ray's 0.5-unit depth.
		var supportDepth = building.id == "laserdrone" ? 2.5f : 1.125f;
		var position = (Vector2)building.transform.position;
		NativeBuildingSeat.Bind(world, building, world.WorldToBlockPos(position + Vector2.down * supportDepth));
	}
}
