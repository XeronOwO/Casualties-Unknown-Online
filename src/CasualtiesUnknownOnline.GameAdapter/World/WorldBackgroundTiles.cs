using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Decoration lives on its native chunk. Descent destroys the overlay with that chunk.</summary>
internal sealed class WorldBackgroundTiles
{
	private static readonly ConditionalWeakTable<Tilemap, WorldBackgroundTiles> Overlays = new();
	private readonly Dictionary<Vector3Int, ushort> _tiles = [];
	private readonly Tilemap _map;

	private WorldBackgroundTiles(Tilemap front)
	{
		var layer = new GameObject("CUO background blocks");
		layer.transform.SetParent(front.transform, false);
		_map = layer.AddComponent<Tilemap>();
		var renderer = layer.AddComponent<TilemapRenderer>();
		var visible = front.GetComponent<TilemapRenderer>();
		renderer.sortingLayerID = visible.sortingLayerID;
		renderer.sortingOrder = visible.sortingOrder - 1;
		renderer.sharedMaterial = visible.sharedMaterial;
		_map.color = new Color(0.59f, 0.64f, 0.69f, 1f);
	}

	internal static ushort Read(WorldGeneration world, Vector2Int position)
	{
		if (Overlays.TryGetValue(world.GetClosestChunk(position), out var layer)
			&& layer._tiles.TryGetValue(Local(world, position), out var block))
		{
			return block;
		}

		return 0;
	}

	internal static void Write(WorldGeneration world, Vector2Int position, ushort block)
	{
		var front = world.GetClosestChunk(position);
		if (!Overlays.TryGetValue(front, out var layer))
		{
			if (block == 0)
			{
				return;
			}

			layer = new WorldBackgroundTiles(front);
			Overlays.Add(front, layer);
		}

		var cell = Local(world, position);
		if (block == 0)
		{
			layer._map.SetTile(cell, null);
			layer._tiles.Remove(cell);
			return;
		}

		if (block >= world.tiles.Length || world.tiles[block] == null)
		{
			throw new ArgumentException("The background tile is missing from the current palette.", nameof(block));
		}

		layer._map.SetTile(cell, world.tiles[block]);
		layer._tiles[cell] = block;
	}

	private static Vector3Int Local(WorldGeneration world, Vector2Int cell) =>
		new(cell.x % WorldGeneration.CHUNKSIZE - world.HALFCHUNKSIZE,
			cell.y % WorldGeneration.CHUNKSIZE - world.HALFCHUNKSIZE, 0);
}
