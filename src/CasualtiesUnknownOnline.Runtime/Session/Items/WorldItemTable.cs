using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// Ground items indexed by instance id. The host publishes its table to late joiners.
/// Guests project the same rows during replay, including while their scene loads.
/// </summary>
internal sealed class WorldItemTable
{
	private readonly Dictionary<ulong, WorldItem> _items = [];

	/// <summary>Read-only view — the snapshot service and the arbitration iterate it.</summary>
	internal IReadOnlyDictionary<ulong, WorldItem> Items => _items;

	/// <summary>Replay decides which objects still belong on the ground. The projection also retains spawn motion.</summary>
	internal IReadOnlyList<WorldItem> ReadGround(IReadOnlyDictionary<ulong, ItemState> rows)
	{
		var ground = new List<WorldItem>(_items.Count);
		foreach (var row in rows.Values)
		{
			if (row.Location.Kind == ItemLocationKind.World)
			{
				ground.Add(_items.TryGetValue(row.Identity.InstanceId, out var projected)
					? projected : KernelBatchItemProjection.ToWorldItem(row));
			}
		}

		return ground;
	}

	/// <summary>Register or overwrite (a drop report re-positions an entry).</summary>
	internal void Set(ulong itemId, WorldItem item) => _items[itemId] = item;

	/// <summary>Register only when absent (a spawn race, an idempotent retransmit) — false when the entry already exists.</summary>
	internal bool RegisterIfAbsent(ulong itemId, WorldItem item)
	{
		if (_items.ContainsKey(itemId))
		{
			return false;
		}

		_items[itemId] = item;
		return true;
	}

	internal bool TryGetValue(ulong itemId, out WorldItem item) => _items.TryGetValue(itemId, out item!);

	internal bool ContainsKey(ulong itemId) => _items.ContainsKey(itemId);

	internal void Remove(ulong itemId) => _items.Remove(itemId);

	internal void Clear() => _items.Clear();
}
