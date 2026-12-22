using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>Retires rows omitted by an explicit, complete carried-inventory boundary.</summary>
internal sealed class CarriedBoundaryReconciler(ItemKernelAuthority kernel, ILogger log)
{
	internal int Reconcile(ulong owner, IReadOnlyList<CharacterItemMsg> items, ulong actor)
	{
		var present = new HashSet<ulong>();
		foreach (var item in items)
		{
			CollectIds(item, present);
		}

		// Resolve ownership and depth against one pre-mutation snapshot. Destroying
		// a parent first would break the chain needed to identify its descendants.
		var stale = new List<(ulong ItemId, int Depth)>();
		foreach (var row in kernel.QueryItems().Values)
		{
			var itemId = row.Identity.InstanceId;
			if (itemId == 0 || present.Contains(itemId)
				|| row.Location.Kind is not (ItemLocationKind.Carried or ItemLocationKind.Contained))
			{
				continue;
			}

			if (ItemLocationChain.CarriedRootOf(row, kernel.FindItem) is not { } root
				|| root.Location.Owner.Value != owner)
			{
				continue;
			}

			var depth = row.Location.Kind == ItemLocationKind.Contained
				? ItemLocationChain.ContainedDepth(itemId, root.Identity.InstanceId, kernel.FindItem)
				: 0;
			stale.Add((itemId, depth));
		}

		var retired = 0;
		foreach (var (itemId, _) in stale.OrderByDescending(row => row.Depth).ThenBy(row => row.ItemId))
		{
			if (kernel.TryDestroy(actor, itemId, TerminalKind.Destroyed, out _, out var rejection))
			{
				retired++;
				log.LogInformation("Carried boundary retired stale item {ItemId} from {Owner}: the complete carried set no longer names it.", itemId, owner);
			}
			else
			{
				log.LogWarning("Carried boundary could not retire stale item {ItemId} from {Owner}: {Reason}.", itemId, owner, rejection?.Message ?? rejection?.Reason.ToString());
			}
		}

		return retired;
	}

	private static void CollectIds(CharacterItemMsg item, HashSet<ulong> ids)
	{
		if (item.InstanceId != 0)
		{
			ids.Add(item.InstanceId);
		}

		foreach (var child in item.Contents)
		{
			CollectIds(child, ids);
		}
	}
}
