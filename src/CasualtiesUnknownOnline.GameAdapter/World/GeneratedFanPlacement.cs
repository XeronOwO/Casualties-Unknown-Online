using System.Runtime.CompilerServices;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>The anchor of a stock fan, captured before its rigidbody can move.</summary>
internal static class GeneratedFanPlacement
{
	private sealed record Anchor(Vector2 Position);

	private static readonly ConditionalWeakTable<FanTrap, Anchor> Anchors = new();

	internal static Vector2 PositionOf(FanTrap fan) =>
		Anchors.GetValue(fan, component => new Anchor(component.transform.position)).Position;

	internal static void BindSupport(WorldGeneration world, BuildingEntity building)
	{
		// DistributeEntities places the fan 0.625 units above the ray hit
		// and reads its support cell 0.5 units below that hit.
		var position = (Vector2)building.transform.position;
		NativeBuildingSeat.Bind(world, building, world.WorldToBlockPos(position + Vector2.down * 1.125f));
	}
}
