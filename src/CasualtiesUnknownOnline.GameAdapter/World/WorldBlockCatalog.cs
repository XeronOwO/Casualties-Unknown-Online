using System.Collections.Generic;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameAdapter.Content;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session.Content;
using CasualtiesUnknownOnline.Runtime.Session.World;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

internal sealed class WorldBlockCatalog(GameAdapterTileContentProvider tiles, ModContentResourceLocationSource mods)
	: ICommandBlockAccess
{
	// The locale keys in WorldGeneration.GetBlockInfo are stable across languages.
	private static readonly string[] Names =
	[
		"air", "lightrock", "gravel", "scrappile", "trashpile", "concretetile", "steeltile",
		"glass", "rubber", "plastic", "heatresistantalloy", "wood", "sand", "sandstone",
		"infinirock", "clay", "soil", "granite", "marble", "limestone", "bricks", "scaffolding",
		"toxirock", "grass", "log", "leaves", "snow", "ice", "thinice", "powdersnow",
		"heavyrock", "fungus", "mushroombody", "mushroomcap", "copper", "ilmenite",
		"heatedrock", "obsidian", "gabbro", "mantle", "crimsongrass", "mush", "indestructiblealloy",
	];

	private WorldGeneration? _world;
	private string? _language;
	private readonly List<ResourceLocationEntry> _entries = [];
	private readonly Dictionary<ContentId, ushort> _indices = [];
	private int _paletteSize;

	public IReadOnlyList<ResourceLocationEntry> Entries
	{
		get
		{
			if (!LocalTravel.Ready)
			{
				return [];
			}

			var world = WorldGeneration.world;
			var language = Locale.GetOther("air");
			if (_world != world || _paletteSize != world.tiles.Length || _language != language)
			{
				Reload(world, language);
			}

			return _entries;
		}
	}

	private void Reload(WorldGeneration world, string language)
	{
		_indices.Clear();
		_entries.Clear();
		for (ushort i = 0; i < Names.Length && i < world.tiles.Length; i++)
		{
			if (i != 0 && world.tiles[i] == null)
			{
				continue;
			}

			var id = ContentId.Parse($"{ContentId.BuiltInNamespace}:{Names[i]}");
			_indices.Add(id, i);
			_entries.Add(new ResourceLocationEntry(id, ModContentKind.Tile, world.GetBlockInfo(i).name));
		}

		foreach (var entry in mods.Entries)
		{
			if (entry.Kind == ModContentKind.Tile && !entry.Id.IsBuiltIn
				&& tiles.TryGetTileIndex(entry.Id.Path, out var index)
				&& index < world.tiles.Length && world.tiles[index] != null)
			{
				_indices.Add(entry.Id, index);
				_entries.Add(entry);
			}
		}

		_world = world;
		_language = language;
		_paletteSize = world.tiles.Length;
	}

	public bool TryResolve(ContentId id, out ushort block)
	{
		block = 0;
		return Entries.Count > 0 && _indices.TryGetValue(id, out block);
	}

	public ushort Read(int x, int y, bool background)
	{
		var world = WorldGeneration.world;
		var pos = new Vector2Int(x, y);
		return background ? WorldBackgroundTiles.Read(world, pos) : world.GetBlock(pos);
	}

	public void Write(DamagedBlock cell)
	{
		var world = WorldGeneration.world;
		var pos = new Vector2Int(cell.X, cell.Y);
		if (cell.Background)
		{
			WorldBackgroundTiles.Write(world, pos, cell.Block);
			return;
		}

		using (CallContext.Enter(CallContext.Origin.BlockEdit))
		{
			BlockDamageCleaner.ClearForAirWrite(world, pos);
			world.SetBlock(pos, cell.Block);
		}
	}
}
