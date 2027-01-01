using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>Late snapshots cannot reclaim spent or socketed items. Reconnect also excludes items held by another player.</summary>
internal static class CharacterInventoryFilter
{
	/// <summary>Reports and grants travel in opposite directions. Only carry forward an unacknowledged
	/// grant while the kernel still assigns it to this recipient and the destination remains available.</summary>
	internal static void PreservePendingGrants(CharacterDataMsg previous, CharacterDataMsg report, ulong owner,
		Func<ulong, ItemState?> find)
	{
		if (previous.PendingGrants is not { Count: > 0 } pending)
		{
			return;
		}

		foreach (var id in pending)
		{
			if (ItemDestinationResolver.FindCarriedItem(report.Items, id) is not null
				|| find(id) is not { Location.Kind: ItemLocationKind.Carried } row || row.Location.Owner.Value != owner
				|| ItemDestinationResolver.FindCarriedItem(previous.Items, id, out var parentId) is not { } item)
			{
				continue;
			}

			if (parentId == 0)
			{
				if (report.Items.Exists(other => other.SlotIndex == item.SlotIndex))
				{
					continue;
				}
				report.Items.Add(CharacterDataClone.Item(item));
			}
			else if (ItemDestinationResolver.FindCarriedItem(report.Items, parentId) is { } container)
			{
				var child = CharacterDataClone.Item(item);
				child.SlotIndex = container.SlotIndex;
				container.Contents.Add(child);
			}
			else
			{
				continue;
			}
			(report.PendingGrants ??= []).Add(id);
		}
	}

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
