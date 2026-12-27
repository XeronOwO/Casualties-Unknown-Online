using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Abstractions;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.GameAdapter;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>
/// Places an authored native site at one grid cell. Foreground cells are committed as one block
/// edit before the host activates any contained items or buildings, so peers receive the terrain
/// first and the existing item/entity start hooks materialize each child once.
/// </summary>
internal sealed class NativeStructurePlacer(
	ISessionControl session,
	IWorldControl world,
	IWorldBlockWritePort blockWriter,
	ILogger<NativeStructurePlacer> log) : INativeStructurePlacement, INativeStructureContentsRestorer
{
	private readonly IWorldBlockWritePort _blockWriter = blockWriter;
	private readonly ISessionControl _session = session;

	private readonly record struct Definition(string Id, string ResourcePath, bool ChildTilemap);

	private readonly record struct StagedEntity(GameObject Instance, bool Active, bool HasTilemap);

	private static readonly IReadOnlyList<Definition> Definitions =
	[
		new("casualties_unknown:biocontainer", "BioContainer", true),
		new("casualties_unknown:brickloot", "Structures/BrickLoot", false),
		new("casualties_unknown:cratepod", "Structures/CratePod", false),
		new("casualties_unknown:crystalspawnplatform", "Structures/CrystalSpawnPlatform", false),
		new("casualties_unknown:lifepod", "Lifepod", true),
		new("casualties_unknown:lifepodcollapsed", "LifepodCollapsed", true),
		new("casualties_unknown:longcorridor", "Structures/LongCorridor", false),
		new("casualties_unknown:medicalbuilding", "Structures/MedicalBuilding", false),
		new("casualties_unknown:minipod", "Structures/MiniPod", false),
		new("casualties_unknown:restspot", "Structures/RestSpot", false),
		new("casualties_unknown:steelbridge", "Structures/SteelBridge", false),
		new("casualties_unknown:steelthing", "Structures/SteelThing", false),
		new("casualties_unknown:woodcross", "Structures/WoodCross", false),
		new("casualties_unknown:woodhorizontal", "Structures/WoodHorizontal", false),
	];

	private static readonly IReadOnlyDictionary<string, Definition> ById =
		Definitions.ToDictionary(definition => definition.Id, StringComparer.OrdinalIgnoreCase);

	public IReadOnlyList<string> StructureIds { get; } = [.. Definitions.Select(definition => definition.Id)];

	public bool TryResolveStructureId(string input, out string canonicalId)
	{
		if (TryResolve(input, out var definition))
		{
			canonicalId = definition.Id;
			return true;
		}

		canonicalId = string.Empty;
		return false;
	}

	public bool TryPlace(string structureId, int originX, int originY, out NativeStructurePlacementFailure failure)
	{
		failure = NativeStructurePlacementFailure.None;
		if (!TryResolve(structureId, out var definition))
		{
			failure = NativeStructurePlacementFailure.UnknownStructure;
			return false;
		}

		var live = WorldGeneration.world;
		if (live == null || !live.worldExists || live.generatingWorld || live.worldGrid == null)
		{
			failure = NativeStructurePlacementFailure.WorldUnavailable;
			return false;
		}

		var prefab = Resources.Load<GameObject>(definition.ResourcePath);
		var tilemap = FindPrimaryTilemap(prefab, definition.ChildTilemap);
		if (prefab == null || tilemap == null)
		{
			failure = NativeStructurePlacementFailure.MissingNativeMap;
			return false;
		}

		if (!TryGetGridOffset(prefab.transform, tilemap.transform, out var mapOffsetX, out var mapOffsetY))
		{
			failure = NativeStructurePlacementFailure.UnsupportedTransform;
			return false;
		}

		var writes = CollectWrites(live, tilemap, mapOffsetX, mapOffsetY, originX, originY, out var hasCells, out failure);
		if (writes is null)
		{
			return false;
		}

		if (!hasCells)
		{
			failure = NativeStructurePlacementFailure.EmptyStructure;
			return false;
		}

		if (!world.CanEditBlocks(writes))
		{
			failure = NativeStructurePlacementFailure.StateCapacity;
			return false;
		}

		PreparedEntities prepared;
		try
		{
			prepared = PrepareEntities(live, prefab, definition.ResourcePath, originX, originY,
				_session.LocalSteamId,
				includeItems: true, includeSpawnHelpers: true, muteSpawnHelpers: false);
		}
		catch (Exception exception)
		{
			log.LogError(exception,
				"[StructurePlacement] could not stage native contents for {StructureId} at ({X},{Y}).",
				definition.Id, originX, originY);
			failure = NativeStructurePlacementFailure.PlacementFailed;
			return false;
		}

		if (writes.Count == 0 && prepared.Count == 0)
		{
			prepared.Dispose();
			failure = NativeStructurePlacementFailure.EmptyStructure;
			return false;
		}

		var previous = writes.Select(write => write with { Block = live.GetBlock(new Vector2Int(write.X, write.Y)) }).ToArray();
		var applied = new List<DamagedBlock>(writes.Count);
		using (prepared)
		{
			try
			{
				using (CallContext.Enter(CallContext.Origin.BlockEdit))
				{
					foreach (var write in writes)
					{
						applied.Add(write);
						_blockWriter.Write(write);
						if (live.GetBlock(new Vector2Int(write.X, write.Y)) != write.Block)
						{
							throw new InvalidOperationException("A native structure block write did not land.");
						}
					}
				}

				world.PublishBlockEdit(writes);
				prepared.Commit(live.worldGrid.transform);
			}
			catch (Exception exception)
			{
				var restored = RestoreBlocks(live, previous, applied, definition, originX, originY);
				var rollbackPublished = true;
				try
				{
					world.PublishBlockEdit(restored);
				}
				catch (Exception publishException)
				{
					rollbackPublished = false;
					log.LogError(publishException,
						"[StructurePlacement] could not publish rollback for {StructureId} at ({X},{Y}).",
						definition.Id, originX, originY);
				}

				log.LogError(exception,
					"[StructurePlacement] native structure {StructureId} failed at ({X},{Y}); restored {Restored}/{Applied} changed cells.",
					definition.Id, originX, originY, restored.Count, applied.Count);
				failure = restored.Count == applied.Count && rollbackPublished
					? NativeStructurePlacementFailure.PlacementFailed
					: NativeStructurePlacementFailure.RollbackFailed;
				return false;
			}
		}

		log.LogInformation(
			"[StructurePlacement] placed native structure {StructureId} at ({X},{Y}) ({Cells} cells, {Contents} contents).",
			definition.Id, originX, originY, writes.Count, prepared.Count);
		return true;
	}

	/// <summary>
	/// Recreates the authored BuildingEntity children after the main-menu saved-world load regenerates the layer.
	/// Foreground blocks and world items are restored by their own saved rows, so this write does not
	/// touch the map or re-run item/spawn helpers.
	/// </summary>
	public (int Applied, int Refused) RestoreContents(IReadOnlyList<PlacedNativeStructureFact> structures)
	{
		var live = WorldGeneration.world;
		if (live == null || !live.worldExists || live.generatingWorld || live.worldGrid == null)
		{
			log.LogError("[StructurePlacement] cannot restore {Count} native structure content row(s): the live world is unavailable.", structures.Count);
			return (0, structures.Count);
		}

		var applied = 0;
		var refused = 0;
		foreach (var fact in structures)
		{
			if (fact.CreatorSteamId == 0
				|| !TryResolveStructureId(fact.StructureId, out var canonicalId)
				|| !ById.TryGetValue(canonicalId, out var definition))
			{
				refused++;
				log.LogWarning("[StructurePlacement] saved native structure {StructureId} at ({X},{Y}) is unavailable in the current content set.",
					fact.StructureId, fact.OriginX, fact.OriginY);
				continue;
			}

			var prefab = Resources.Load<GameObject>(definition.ResourcePath);
			if (prefab == null)
			{
				refused++;
				log.LogWarning("[StructurePlacement] saved native structure {StructureId} at ({X},{Y}) has no loaded resource.",
					canonicalId, fact.OriginX, fact.OriginY);
				continue;
			}

			try
			{
				using var prepared = PrepareEntities(live, prefab, definition.ResourcePath, fact.OriginX, fact.OriginY,
					fact.CreatorSteamId,
					includeItems: false, includeSpawnHelpers: true, muteSpawnHelpers: true);
				prepared.Commit(live.worldGrid.transform);
				applied++;
			}
			catch (Exception exception)
			{
				refused++;
				log.LogError(exception,
					"[StructurePlacement] could not restore native contents for {StructureId} at ({X},{Y}).",
					canonicalId, fact.OriginX, fact.OriginY);
			}
		}

		log.LogInformation("[StructurePlacement] restored native structure contents ({Applied}/{Total} placements).",
			applied, structures.Count);
		return (applied, refused);
	}

	private bool TryResolve(string input, out Definition definition)
	{
		definition = default;
		if (ContentId.TryParse(input, out var id))
		{
			return id.IsBuiltIn && ById.TryGetValue(id.ToString(), out definition);
		}

		return ContentId.TryCreate(ContentId.BuiltInNamespace, input, out var bare)
			&& ById.TryGetValue(bare.ToString(), out definition);
	}

	private static Tilemap? FindPrimaryTilemap(GameObject? prefab, bool childTilemap)
	{
		if (prefab == null)
		{
			return null;
		}

		return childTilemap
			? prefab.transform.Cast<Transform>().Select(child => child.GetComponent<Tilemap>()).FirstOrDefault(map => map != null)
			: prefab.GetComponent<Tilemap>();
	}

	private static bool TryGetGridOffset(Transform root, Transform map, out int x, out int y)
	{
		x = 0;
		y = 0;
		if (!HasIdentityRotation(root.localRotation) || !HasUnitScale(root.localScale))
		{
			return false;
		}

		if (map == root)
		{
			return true;
		}

		var position = map.localPosition;
		if (!HasIdentityRotation(map.localRotation) || !HasUnitScale(map.localScale)
			|| !Mathf.Approximately(position.z, 0f)
			|| !TryGridOffset(position.x, out x) || !TryGridOffset(position.y, out y))
		{
			return false;
		}

		return true;
	}

	private static bool HasIdentityRotation(Quaternion rotation) => Mathf.Abs(Quaternion.Dot(rotation, Quaternion.identity)) > 0.99999f;

	private static bool HasUnitScale(Vector3 scale) => Mathf.Approximately(scale.x, 1f)
		&& Mathf.Approximately(scale.y, 1f) && Mathf.Approximately(scale.z, 1f);

	private static bool TryGridOffset(float value, out int offset)
	{
		offset = Mathf.RoundToInt(value);
		return Mathf.Abs(value - offset) < 0.001f;
	}

	private static List<DamagedBlock>? CollectWrites(
		WorldGeneration live,
		Tilemap tilemap,
		int mapOffsetX,
		int mapOffsetY,
		int originX,
		int originY,
		out bool hasCells,
		out NativeStructurePlacementFailure failure)
	{
		failure = NativeStructurePlacementFailure.None;
		hasCells = false;
		var writes = new List<DamagedBlock>();
		foreach (var cell in tilemap.cellBounds.allPositionsWithin)
		{
			var tile = tilemap.GetTile(cell);
			if (tile == null)
			{
				continue;
			}

			hasCells = true;

			var x = originX + mapOffsetX + cell.x;
			var y = originY + mapOffsetY + cell.y;
			if (x < 0 || y < 0 || x >= live.width || y >= live.height)
			{
				failure = NativeStructurePlacementFailure.OutsideLayer;
				return null;
			}

			var block = tile == live.specialNullTile
				? (ushort)0
				: (ushort)Array.IndexOf(live.tiles, tile);
			if (block == ushort.MaxValue)
			{
				failure = NativeStructurePlacementFailure.UnsupportedTile;
				return null;
			}

			var standing = live.GetBlock(new Vector2Int(x, y));
			if (standing != 0)
			{
				failure = NativeStructurePlacementFailure.Occupied;
				return null;
			}

			if (block != 0)
			{
				writes.Add(new DamagedBlock(x, y, block));
			}
		}

		return writes;
	}

	private PreparedEntities PrepareEntities(
		WorldGeneration live,
		GameObject prefab,
		string resourcePath,
		int originX,
		int originY,
		ulong creatorSteamId,
		bool includeItems,
		bool includeSpawnHelpers,
		bool muteSpawnHelpers)
	{
		var staging = new GameObject("CUO native structure placement staging");
		staging.SetActive(false);
		var contents = new List<StagedEntity>();
		var position = live.BlockToWorldPos(new Vector2Int(originX, originY)) - Vector2.one * 0.5f;
		try
		{
			foreach (Transform child in prefab.transform)
			{
				var item = child.GetComponent<Item>();
				var building = child.GetComponent<BuildingEntity>();
				if (building == null && !(includeItems && item != null)
					&& !(includeSpawnHelpers && child.gameObject.name == "DOSPAWN"))
				{
					continue;
				}

				var copy = Object.Instantiate(
					child.gameObject,
					position + (Vector2)child.localPosition,
					child.localRotation,
					staging.transform);
				copy.SetActive(false);
				if (muteSpawnHelpers && child.gameObject.name == "DOSPAWN")
				{
					foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
					{
						behaviour.enabled = false;
					}
				}

				if (building != null)
				{
					var replay = copy.GetComponent<NativeStructureChildReplay>() ?? copy.AddComponent<NativeStructureChildReplay>();
					replay.Initialize(resourcePath, child.GetSiblingIndex());
					RuntimeEntityCreation.Stamp(copy.GetComponent<BuildingEntity>()!, replay.StableCreationKey(creatorSteamId, copy.transform.position));
				}

				contents.Add(new StagedEntity(copy, child.gameObject.activeSelf, copy.GetComponent<Tilemap>() != null));
			}

			return new PreparedEntities(staging, contents);
		}
		catch
		{
			foreach (var content in contents)
			{
				if (content.Instance != null)
				{
					Object.Destroy(content.Instance);
				}
			}

			Object.Destroy(staging);
			throw;
		}
	}

	private List<DamagedBlock> RestoreBlocks(
		WorldGeneration live,
		IReadOnlyList<DamagedBlock> previous,
		IReadOnlyList<DamagedBlock> applied,
		Definition definition,
		int originX,
		int originY)
	{
		var restored = new List<DamagedBlock>(applied.Count);
		using (CallContext.Enter(CallContext.Origin.BlockEdit))
		{
			for (var index = applied.Count - 1; index >= 0; index--)
			{
				var old = previous[index];
				try
				{
					_blockWriter.Write(old);
				}
				catch (Exception exception)
				{
					log.LogError(exception,
						"[StructurePlacement] failed to restore block ({X},{Y}) for {StructureId}.",
						old.X, old.Y, definition.Id);
				}

				if (live.GetBlock(new Vector2Int(old.X, old.Y)) == old.Block)
				{
					restored.Add(old);
				}
			}
		}

		if (restored.Count != applied.Count)
		{
			log.LogCritical(
				"[StructurePlacement] rollback was incomplete for {StructureId} at ({X},{Y}): restored {Restored}/{Applied} cells.",
				definition.Id, originX, originY, restored.Count, applied.Count);
		}

		return restored;
	}

	private sealed class PreparedEntities(GameObject staging, List<StagedEntity> contents) : IDisposable
	{
		private readonly GameObject _staging = staging;
		private readonly List<StagedEntity> _contents = contents;
		private bool _committed;

		internal int Count => _contents.Count;

		internal void Commit(Transform worldGrid)
		{
			foreach (var content in _contents)
			{
				content.Instance.SetActive(false);
				content.Instance.transform.SetParent(content.HasTilemap ? worldGrid : null, true);
				if (content.Active)
				{
					content.Instance.SetActive(true);
				}
			}

			_committed = true;
			Object.Destroy(_staging);
		}

		public void Dispose()
		{
			if (_committed)
			{
				return;
			}

			foreach (var content in _contents)
			{
				if (content.Instance == null)
				{
					continue;
				}

				content.Instance.SetActive(false);
				Object.Destroy(content.Instance);
			}

			Object.Destroy(_staging);
		}
	}
}
