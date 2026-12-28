using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Index children once per projection. The read model is live, so the index must not survive a commit.</summary>
internal sealed class KernelItemTree
{
	private readonly IReadOnlyDictionary<ulong, ItemState> _rows;
	private readonly Dictionary<ulong, List<ulong>> _children = [];

	internal KernelItemTree(IReadOnlyDictionary<ulong, ItemState> rows)
	{
		_rows = rows;
		foreach (var row in rows.Values)
		{
			if (row.Location.Kind != ItemLocationKind.Contained)
			{
				continue;
			}
			var parent = row.Location.ParentItemId;
			if (!_children.TryGetValue(parent, out var children))
			{
				_children[parent] = children = [];
			}
			children.Add(row.Identity.InstanceId);
		}
		foreach (var children in _children.Values)
		{
			children.Sort();
		}
	}

	internal CharacterItemMsg Project(ItemState row)
	{
		var result = ItemKernelCodec.ToCharacterItem(row);
		if (_children.TryGetValue(row.Identity.InstanceId, out var children))
		{
			foreach (var id in children)
			{
				result.Contents.Add(Project(_rows[id]));
			}
		}
		return result;
	}

	// The wire carries one row per item. Keep the kernel's Contained children
	// attached to the same ground parent without giving them independent motion.
	internal IReadOnlyCollection<WorldItem> ForSnapshot(IReadOnlyDictionary<ulong, WorldItem> ground)
	{
		if (_children.Count == 0 && ground.Values is IReadOnlyCollection<WorldItem> values)
		{
			return values;
		}
		var result = new List<WorldItem>(ground.Values);
		for (var i = 0; i < result.Count; i++)
		{
			var parent = result[i];
			if (!_children.TryGetValue(parent.ItemId, out var children))
			{
				continue;
			}
			foreach (var id in children)
			{
				if (!ground.ContainsKey(id))
				{
					result.Add(new WorldItem(id, ItemKernelCodec.ToCharacterItem(_rows[id]), parent.Pos,
						default, parent.ItemId, 0f, false, parent.Pos));
				}
			}
		}
		return result;
	}

	// Native restore and generation load a whole container at once.
	internal IReadOnlyList<WorldItem> ForLanding(IReadOnlyList<WorldItem> ground)
	{
		WorldItem[]? updated = null;
		for (var i = 0; i < ground.Count; i++)
		{
			var root = ground[i];
			if (_children.ContainsKey(root.ItemId) && _rows.TryGetValue(root.ItemId, out var row)
				&& row.Location.Kind == ItemLocationKind.World && row.Identity.DefinitionId == root.Item.ItemId)
			{
				updated ??= [.. ground];
				updated[i] = root with { Item = Project(row) };
			}
		}
		return updated ?? ground;
	}
}
