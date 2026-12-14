using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>Late snapshots cannot reclaim spent or socketed items. Reconnect also excludes items held by another player.</summary>
internal static class CharacterInventoryFilter
{
	internal static void RemoveRetired(List<CharacterItemMsg> items, Func<ulong, ItemState?> find,
		ulong? restoringOwner = null, List<ulong>? dropped = null)
	{
		for (var index = items.Count - 1; index >= 0; index--)
		{
			var item = items[index];
			if (item.InstanceId != 0 && find(item.InstanceId) is { } row && (row.Location.Kind == ItemLocationKind.Terminal || row.Location.Socket.HasValue
				|| (restoringOwner is { } owner && HeldByAnother(row, owner, find))))
			{
				items.RemoveAt(index);
				dropped?.Add(item.InstanceId);
			}
			else if (item.Contents.Count > 0)
			{
				RemoveRetired(item.Contents, find, restoringOwner, dropped);
			}
		}
	}

	private static bool HeldByAnother(ItemState row, ulong owner, Func<ulong, ItemState?> find)
	{
		var holder = ItemLocationChain.HolderOf(row, find);
		if (holder == 0 && row.Location.Kind is ItemLocationKind.Applied or ItemLocationKind.Contained)
		{
			holder = row.Location.Owner.Value;
		}
		return holder != 0 && holder != owner;
	}
}
