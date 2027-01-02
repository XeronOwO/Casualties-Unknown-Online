using System.Collections.Generic;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// A first statement for an entirely new bag can create all its rows in one commit.
/// Container sync can also relocate existing items, so a mixed or repeated statement
/// must take the ordinary registration-only path instead.
/// </summary>
internal static class CarriedTreeRegistration
{
	internal static bool TryCreate(ulong owner, CharacterItemMsg root, ItemKernelAuthority kernel, RefusedItemCreations refused)
	{
		if (root.Contents.Count == 0 || kernel.FindItem(root.InstanceId) != null)
		{
			return false;
		}

		var seen = new HashSet<ulong>();
		return IsFresh(root) && kernel.TrySyncContainerFacts(owner, root, out _, out _);

		bool IsFresh(CharacterItemMsg item)
		{
			if (item.InstanceId == 0 || !seen.Add(item.InstanceId) || refused.TryGet(item.InstanceId, out _)
				|| kernel.FindItem(item.InstanceId) != null)
			{
				return false;
			}

			foreach (var child in item.Contents)
			{
				if (!IsFresh(child))
				{
					return false;
				}
			}
			return true;
		}
	}
}
