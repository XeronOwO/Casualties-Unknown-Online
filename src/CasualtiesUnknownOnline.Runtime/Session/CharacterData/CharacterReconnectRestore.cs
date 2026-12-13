using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.CharacterData;

/// <summary>
/// Orders the reconnect restore's writes so a guest replaying the journal can always
/// apply them: the kernel's terminal player facts are projected over the snapshot, a
/// newly adopted transport id gets its player row before any batch names it as an item
/// owner, and only then do the item re-key and the item arbitration run. The guest
/// applies batches in commit order and refuses a carried item whose owner it has not
/// learned yet, so the item batch used to stall its replay on the first revision after
/// the reconnect and turn it into an endless range request (2026-11-20, A2).
/// </summary>
public sealed class CharacterReconnectRestore(
	PlayerKernelRestoreProjection playerKernelRestore,
	PlayerKernelLimbProjection playerLimbKernel,
	IItemControl items,
	ILogger<CharacterReconnectRestore> log)
{
	private readonly PlayerKernelRestoreProjection _playerKernelRestore = playerKernelRestore;
	private readonly PlayerKernelLimbProjection _playerLimbKernel = playerLimbKernel;
	private readonly IItemControl _items = items;
	private readonly ILogger<CharacterReconnectRestore> _log = log;

	/// <summary>
	/// Prepare the snapshot for the restore send. <paramref name="adoptedFrom"/> is the
	/// previous transport id when this reconnect adopted that id's saved character; the
	/// item re-key commits under <paramref name="steamId"/>, so that id's player status
	/// batch is committed first.
	/// </summary>
	public void Prepare(ulong steamId, CharacterDataMsg data, ulong? adoptedFrom)
	{
		// The kernel is the authority for terminal player facts; project it over the
		// snapshot before anything reads the snapshot back into the kernel.
		_playerKernelRestore.Apply(steamId, data);

		if (adoptedFrom is { } oldPeer)
		{
			// The adopted transport id is new to the kernel: create its player row from
			// the projected snapshot now, so the re-key is never the first batch a guest
			// replaying the journal meets that names this player.
			_playerLimbKernel.SyncFromCharacterData(steamId, data);
			_items.ReassignOwner(oldPeer, steamId);
		}

		DropIneligibleItems(steamId, data); // Free stale slots before the transfer merge finds a placement.
		MergeTransferredItems(steamId, data);
		DropIneligibleItems(steamId, data); // Merged trees must not reintroduce stale or spent rows.
	}

	/// <summary>
	/// The snapshot is the guest's last report, and a reconnect may follow an item
	/// it handed over: the host's take moved the kernel row to the host, and the
	/// transfer-table entry went with the guest's body. The kernel can also record
	/// a committed consumption before the next snapshot. Filter after merging so
	/// either source is checked against those facts. An unjudged id is kept (a pickup
	/// moments before the disconnect is exactly what this restore is for). The item
	/// still lives inside its container, so the walk is recursive.
	/// </summary>
	private void DropIneligibleItems(ulong steamId, CharacterDataMsg data)
	{
		var dropped = new List<ulong>();
		CharacterInventoryFilter.RemoveRetired(data.Items, _items.FindJudgedItem, steamId, dropped);
		if (dropped.Count > 0)
		{
			_log.LogInformation("[Character] the restore of {Peer} omits {Count} item(s) the kernel records as terminal or another owner's: {Items}.",
				steamId, dropped.Count, string.Join(", ", dropped));
		}
	}

	/// <summary>
	/// Merge the host's authoritative ownership record (the transfer table — what the
	/// arbitration moved into the guest's hands, never overwritten by the guest's own
	/// reports) over the guest's last snapshot, and name both halves of the result: how
	/// many entries updated a node the snapshot already carried, and how many had to be
	/// appended because it carried the id nowhere. The rules live in
	/// <see cref="TransferTableRestoreMerge"/>.
	/// </summary>
	private void MergeTransferredItems(ulong steamId, CharacterDataMsg data)
	{
		var transferred = _items.GetTransferredItems(steamId);
		if (transferred.Count == 0)
		{
			return;
		}

		// Appended trees are scrubbed in place; leave the source ledger's references alone.
		var entries = transferred.Select(entry => entry with { Item = CharacterDataClone.Item(entry.Item) }).ToArray();
		var outcome = TransferTableRestoreMerge.Apply(data, entries);
		RestoreMissingChildren(steamId, data, entries);
		_log.LogInformation("Merged {Matched} transfer-table items onto the restore of {Peer} ({Appended} appended — the snapshot did not carry them; {Unplaced} unplaceable; {Total} items total).",
			outcome.Matched, steamId, outcome.Appended, outcome.Unplaced, data.Items.Count);
		if (outcome.Unplaced > 0)
		{
			_log.LogWarning("The restore of {Peer} cannot place {Unplaced} transfer-table item(s): the snapshot does not carry them anywhere and their entries state no body placement (a container content's slot is its parent's, and the table cannot state the parent — an item moved into a container after the last 1 Hz report). They are dropped by name, not silently.",
				steamId, outcome.Unplaced);
		}
	}

	// A report sent before a transfer can still contain the bag while omitting its new child.
	// Preserve every placement the snapshot does name, including a child moved to another bag.
	private void RestoreMissingChildren(ulong steamId, CharacterDataMsg data, IReadOnlyList<WorldItem> entries)
	{
		var present = new HashSet<ulong>();
		Index(data.Items);
		foreach (var entry in entries)
		{
			if (entry.Item.Contents.Count == 0 || entry.ItemId == 0
				|| data.Items.Find(i => i.InstanceId == entry.ItemId) is not { } bag
				|| _items.FindJudgedItem(entry.ItemId) is not { } root || root.Identity.DefinitionId != bag.ItemId
				|| root.Location.Kind != ItemLocationKind.Carried || root.Location.Owner.Value != steamId)
			{
				continue;
			}

			foreach (var child in entry.Item.Contents)
			{
				if (child.InstanceId == 0 || present.Contains(child.InstanceId)
					|| _items.FindJudgedItem(child.InstanceId) is not { } row || row.Identity.DefinitionId != child.ItemId
					|| row.Location != ItemLocation.Contained(root.Location.Owner, entry.ItemId))
				{
					continue;
				}
				var recovered = ItemKernelCodec.ToCharacterItem(row);
				recovered.SlotIndex = bag.SlotIndex;
				bag.Contents.Add(recovered);
				present.Add(child.InstanceId);
			}
		}

		void Index(List<CharacterItemMsg> items)
		{
			foreach (var item in items)
			{
				present.Add(item.InstanceId);
				Index(item.Contents);
			}
		}
	}
}
