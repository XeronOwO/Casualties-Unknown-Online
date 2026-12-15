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
}
