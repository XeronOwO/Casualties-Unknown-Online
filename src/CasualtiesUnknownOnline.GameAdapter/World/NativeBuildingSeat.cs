using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal static class NativeBuildingSeat
{
	/// <summary>Registers the support cell and the chunk listener that native generation installs.</summary>
	internal static void Bind(WorldGeneration world, BuildingEntity building, Vector2Int seat)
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
}
