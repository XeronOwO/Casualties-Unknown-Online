using System;
using System.Collections.Generic;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// The spawn guard needs to know whether the id already has a local copy, not
/// which copy to operate on. Consult the live id index first; on a miss, reuse
/// the candidates of the old two scans for this synchronous landing batch.
/// Other callers still use the full live lookup, including same-frame pickup.
/// </summary>
internal static class WorldItemLandingLookup
{
	private static bool _inServiceUpdate;
	private static WorldGeneration? _world;
	private static bool _sawMiss;
	private static Dictionary<ulong, List<(Item Item, bool Registered)>>? _candidates;

	internal static void BeginServiceUpdate() => _inServiceUpdate = true;

	internal static void EndServiceUpdate()
	{
		_inServiceUpdate = false;
		_world = null;
		_sawMiss = false;
		_candidates = null;
	}

	/// <summary>Generation may complete from a native coroutine, outside the plugin pump.</summary>
	internal static Scope EnterReconcile()
	{
		if (_inServiceUpdate)
		{
			return default;
		}

		BeginServiceUpdate();
		return new Scope(ownsBatch: true);
	}

	internal readonly struct Scope(bool ownsBatch) : IDisposable
	{
		public void Dispose()
		{
			if (ownsBatch)
			{
				EndServiceUpdate();
			}
		}
	}

	internal static bool Contains(ulong id)
	{
		if (ItemInstanceId.TryFindItem(id, out var indexed) && !ItemWorldSync.IsDisplayProxy(indexed))
		{
			return true;
		}

		if (!_inServiceUpdate || id == 0 || indexed != null) // Unity object — ==
		{
			// A rejected index hit (e.g. an id carried by a proxy) still uses
			// the live fallback, not the batch's earlier observations.
			return RemoteItemSceneOps.FindWorldItem(id) != null; // Unity object — ==
		}

		var world = WorldGeneration.world;
		if (!ReferenceEquals(_world, world))
		{
			_world = world;
			_sawMiss = false;
			_candidates = null;
		}

		// Keep a lone miss on the old path; only a repeated miss pays to
		// collect the batch's candidates.
		if (!_sawMiss)
		{
			_sawMiss = true;
			return RemoteItemSceneOps.FindWorldItem(id) != null; // Unity object — ==
		}

		_candidates ??= Capture();

		if (!_candidates.TryGetValue(id, out var candidates))
		{
			return false;
		}

		foreach (var (item, registered) in candidates)
		{
			if (item == null // Unity object — ==
				|| !(registered ? Item.allItems.Contains(item) : item.gameObject.activeInHierarchy)
				|| ItemWorldSync.IsDisplayProxy(item))
			{
				continue;
			}

			if (ItemInstanceId.Read(item) == id)
			{
				return true;
			}
		}

		return false;
	}

	// Normal writes are visible through the live index immediately. A displaced
	// holder can outlive the new one, though, and then be visible only to the
	// fallback. Let the next miss collect both candidates again.
	internal static void InvalidateOnDisplacement() => _candidates = null;

	private static Dictionary<ulong, List<(Item Item, bool Registered)>> Capture()
	{
		var candidates = new Dictionary<ulong, List<(Item Item, bool Registered)>>();
		foreach (var item in Item.allItems)
		{
			Add(item, registered: true);
		}

		// Keep inactive candidates as well: a previously unregistered object can
		// become visible during this pump. Contains still checks activeInHierarchy
		// before accepting a scene-only candidate, just like the original scan.
		foreach (var item in Object.FindObjectsOfType<Item>(includeInactive: true))
		{
			Add(item, registered: false);
		}

		return candidates;

		void Add(Item item, bool registered)
		{
			if (item == null) // Unity object — ==
			{
				return;
			}

			var id = ItemInstanceId.Read(item);
			if (id == 0)
			{
				return;
			}

			if (!candidates.TryGetValue(id, out var copies))
			{
				copies = [];
				candidates.Add(id, copies);
			}

			copies.Add((item, registered));
		}
	}
}
