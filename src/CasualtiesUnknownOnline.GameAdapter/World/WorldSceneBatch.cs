using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>Share scene membership during one service update. Check live state at each use.</summary>
internal static class WorldSceneBatch
{
	private static bool _active;
	private static WorldGeneration? _world;
	private static BuildingEntity[]? _buildings;
	private static TraderScript[]? _traders;

	internal static void Begin()
	{
		_active = true;
	}

	internal static void End()
	{
		_active = false;
		_world = null;
		Invalidate();
	}

	internal static void Invalidate()
	{
		_buildings = null;
		_traders = null;
	}

	// World entry and a layer transition can both happen inside the service pump.
	private static bool InWorld()
	{
		if (!_active || WorldGeneration.world == null) // Unity object — ==
		{
			return false;
		}

		if (!ReferenceEquals(_world, WorldGeneration.world))
		{
			Invalidate();
			_world = WorldGeneration.world;
		}

		return true;
	}

	// A blast or a generated cavity can remove many support cells in one receive pass.
	// Include inactive buildings. Their support is still checked against the live cell.
	internal static BuildingEntity[] Buildings() =>
		InWorld() ? _buildings ??= ReadBuildings() : ReadBuildings();

	private static BuildingEntity[] ReadBuildings() =>
		Object.FindObjectsByType<BuildingEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None);

	// A trader snapshot arrives as one message per trader. Preserve the native lookup
	// order and read activation, origin and position at dispatch, even within a batch.
	internal static IEnumerable<TraderScript> ActiveTraders()
	{
		var traders = InWorld() ? _traders ??= ReadTraders() : ReadTraders();
		foreach (var trader in traders)
		{
			if (trader != null && trader.gameObject.activeInHierarchy) // Unity object — ==
			{
				yield return trader;
			}
		}
	}

	private static TraderScript[] ReadTraders() =>
		Object.FindObjectsByType<TraderScript>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
}
