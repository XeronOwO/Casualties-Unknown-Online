using System.Buffers;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CasualtiesUnknownOnline.GameAdapter.Patches;

/// <summary>
/// Opening a cavity refreshes the same chunk once per cell, then again on
/// receipt of the host's replies. Read the actual tilemap on each call so
/// other pending edits in the chunk are still visible to seating checks.
/// </summary>
[HarmonyPatch(typeof(WorldGeneration), nameof(WorldGeneration.UpdateChunk), [typeof(Vector2Int)])]
internal static class WorldGenerationUpdateChunkPatch
{
	private static bool Prefix(WorldGeneration __instance, Vector2Int chunk, ushort[,] ___worldBlocks)
	{
		if (__instance.generatingWorld || !ReferenceEquals(WorldGeneration.world, __instance))
		{
			return true;
		}

		var size = WorldGeneration.CHUNKSIZE;
		var half = __instance.HALFCHUNKSIZE;
		var start = chunk * size;
		var map = __instance.GetClosestChunk(start);
		var bounds = new BoundsInt(-half, -half, 0, size, size, 1);
		var count = size * size;
		var current = ArrayPool<TileBase>.Shared.Rent(count);
		try
		{
			if (map.GetTilesBlockNonAlloc(bounds, current) != count)
			{
				return true;
			}

			// Unity returns rows with x varying fastest. Keep the game's write
			// order and let custom tiles run their own refresh behavior.
			var palette = __instance.tiles;
			for (var x = 0; x < size; x++)
			{
				for (var y = 0; y < size; y++)
				{
					var target = palette[___worldBlocks[start.x + x, start.y + y]];
					if (ReferenceEquals(current[y * size + x], target) && (target is null || target.GetType() == typeof(Tile)))
					{
						continue;
					}

					map.SetTile(new Vector3Int(x - half, y - half, 0), target);
				}
			}
		}
		finally
		{
			ArrayPool<TileBase>.Shared.Return(current, clearArray: true);
		}

		// A support check can itself change the terrain. Never defer it across
		// writes or hold the scratch buffer while subscribers run.
		__instance.ChunkUpdated[chunk.x, chunk.y].Invoke();
		return false;
	}
}
