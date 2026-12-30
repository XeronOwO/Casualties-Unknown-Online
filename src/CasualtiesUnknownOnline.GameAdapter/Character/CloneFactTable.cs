using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Players;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.CharacterData;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Merge inventory events into each remote owner's render snapshot. Before the 1 Hz snapshot
/// replaces it, report any divergence that might otherwise hide a missed event.
/// </summary>
internal sealed class CloneFactTable(ILogger log)
{
	private readonly ILogger _log = log;
	private readonly StreamLogWindow<byte> _carried = new();
	private readonly StreamLogWindow<byte> _limbs = new();

	private readonly Dictionary<ulong, CharacterDataMsg> _cloneData = [];

	public event Action<ulong>? CloneSnapshotUpdated;

	internal IReadOnlyDictionary<ulong, CharacterDataMsg> CloneData => _cloneData;

	internal void Clear()
	{
		_cloneData.Clear();
		_carried.Reset();
		_limbs.Reset();
	}

	// The archive survives a reconnect. A clone belongs only to its current connection.
	internal void ForgetOwner(ulong owner) => _cloneData.Remove(owner);

	private void ReportCarriedUpdate(ulong owner, CharacterItemMsg item)
	{
		if (_carried.TryLog(0, Environment.TickCount, out var count))
		{
			_log.LogInformation("[CarriedSync] applied {Type} (id {ItemId}) to {Owner}'s snapshot; {Count} other updates.", item.ItemId, item.InstanceId, owner, count);
		}
		else
		{
			_log.LogDebug("[CarriedSync] applied {Type} (id {ItemId}) to {Owner}, slot={Slot}.", item.ItemId, item.InstanceId, owner, item.SlotIndex);
		}
	}

	/// <summary>Apply by instance id. Without a known slot, preserve the old slot or wait for a snapshot.</summary>
	internal void ApplyCarriedSync(ulong owner, CharacterItemMsg item, bool slotKnown)
	{
		if (!_cloneData.TryGetValue(owner, out var data))
		{
			_log.LogInformation("[CarriedSync] no snapshot for owner {Owner} yet — the 1 Hz snapshot will carry the change.", owner);
			return;
		}

		var idx = data.Items.FindIndex(i => i.InstanceId == item.InstanceId);
		if (idx < 0)
		{
			// A nested container moved (a pouch inside a backpack): replace it
			// inside the parent's recursive contents — the full parent capture
			// is the event, so the clone's fact tree stays exact. When the
			// event also has a real top-level slot/limb home (slotKnown +
			// non-(-1) SlotIndex), the item has left that container: move it
			// from any nested position to the top-level fact list instead of
			// leaving the stale nested copy behind.
			if (CarriedItemUseTree.Replace(data.Items, item.InstanceId, item))
			{
				if (slotKnown && item.SlotIndex != -1)
				{
					for (var i = 0; i < data.Items.Count; i++)
					{
						if (CarriedItemUseTree.Remove(data.Items[i].Contents, item.InstanceId))
						{
							break;
						}
					}

					data.Items.Add(item);
				}

				RemoveMovedDescendantDuplicates(data.Items, item);
				HeadMouthRule.Refresh(data);
				ReportCarriedUpdate(owner, item);
				CloneSnapshotUpdated?.Invoke(owner);
				return;
			}

			if (!slotKnown)
			{
				_log.LogInformation("[CarriedSync] {Type} (id {ItemId}) not in {Owner}'s snapshot and slot unknown — the 1 Hz snapshot will carry the change.", item.ItemId, item.InstanceId, owner);
				return;
			}

			// A freshly picked-up item — append it (the clone renders it in its
			// slot; a worn item's limb encoding matches the wear loop).
			data.Items.Add(item);
			RemoveMovedDescendantDuplicates(data.Items, item);
			_log.LogInformation("[CarriedSync] added {Type} (id {ItemId}) to {Owner}'s snapshot — re-rendering the clone.", item.ItemId, item.InstanceId, owner);
		}
		else
		{
			if (!slotKnown)
			{
				// A use whose slot could not be resolved (or a world entry) —
				// the item's place in the snapshot is unchanged.
				item.SlotIndex = data.Items[idx].SlotIndex;
			}

			data.Items[idx] = item;
			RemoveMovedDescendantDuplicates(data.Items, item);
			ReportCarriedUpdate(owner, item);
		}

		HeadMouthRule.Refresh(data);
		CloneSnapshotUpdated?.Invoke(owner);
	}

	/// <summary>
	/// The owner's starting supplies with self-assigned ids arrived (the guest
	/// reports its carried inventory once its generation finished): merge them
	/// into its fact table — the clone renders the supplies immediately and the
	/// snapshot divergence check sees the entries as already-known instead of a
	/// phantom pickup (the id binding happens between the guest's early id-less
	/// snapshots and its self-assignment; without the merge, every binding read
	/// as "a new carried item without an event"). The owner's 1 Hz snapshot
	/// replaces the table wholesale afterwards, so the merge only needs to cover
	/// the window before it.
	/// </summary>
	internal void ApplyCarriedInventory(ulong owner, IReadOnlyList<CharacterItemMsg> items)
	{
		if (_cloneData.TryGetValue(owner, out var data))
		{
			foreach (var item in items)
			{
				var idx = data.Items.FindIndex(i => i.InstanceId == item.InstanceId);
				if (idx >= 0)
				{
					data.Items[idx] = item; // a 1 Hz snapshot already carried it — the self-assigned id is the binding
				}
				else
				{
					data.Items.Add(item);
				}
			}
		}
		else
		{
			// No snapshot yet (the report rides ahead of the guest's first 1 Hz
			// snapshot) — seed the fact table so the merge above happens then.
			_cloneData[owner] = new CharacterDataMsg { OwnerSteamId = owner, Items = [.. items] };
		}

		if (_cloneData.TryGetValue(owner, out var merged))
		{
			HeadMouthRule.Refresh(merged);
		}

		_log.LogInformation("[CarriedSync] merged {Count} starting supplies into {Owner}'s snapshot.", items.Count, owner);
		CloneSnapshotUpdated?.Invoke(owner);
	}

	/// <summary>
	/// A carried item left an inventory into the world (the ItemDropped event — fired locally by
	/// the dropper and on every receiving side): remove it from every owner's fact table.
	/// World-side drops (a container's spill) match nothing — harmless.
	/// </summary>
	internal void RemoveCarriedItem(ulong itemId)
	{
		foreach (var owner in _cloneData.Keys)
		{
			RemoveOwnedRow(owner, itemId, "re-rendering the clone.");
		}
	}

	/// <summary>
	/// An operation's own report destroyed ONE owner's carried row (the <c>CarriedItemRetired</c>
	/// event — a craft's Destroyed entry; the host attributed the id to that owner). Retire it from
	/// THAT owner's fact table only, top-level or nested: a report may not name another member's
	/// item, so nobody else's row is touched, and an owner whose table does not hold the id has
	/// nothing to retire.
	/// </summary>
	internal void RetireCarriedItem(ulong owner, ulong itemId) =>
		RemoveOwnedRow(owner, itemId, "the operation's report destroyed it; re-rendering the clone.");

	private void RemoveOwnedRow(ulong owner, ulong itemId, string reason)
	{
		if (!_cloneData.TryGetValue(owner, out var data))
		{
			return;
		}

		if (data.Items.RemoveAll(i => i.InstanceId == itemId) > 0)
		{
			HeadMouthRule.Refresh(data);
			_log.LogInformation("[CarriedSync] removed {ItemId} from {Owner}'s snapshot — {Reason}", itemId, owner, reason);
			CloneSnapshotUpdated?.Invoke(owner);
			return;
		}

		foreach (var entry in data.Items)
		{
			if (CarriedItemUseTree.Remove(entry.Contents, itemId))
			{
				HeadMouthRule.Refresh(data);
				_log.LogInformation("[CarriedSync] removed {ItemId} from {Owner}'s snapshot contents — {Reason}", itemId, owner, reason);
				CloneSnapshotUpdated?.Invoke(owner);
				return;
			}
		}
	}

	/// <summary>Apply a committed move to the remote displays, including a third player's view of both bags.</summary>
	internal void ApplyTransfer(PlayerInventoryTransferEvent transfer, ulong local)
	{
		var id = transfer.Item.Identity.InstanceId;
		var from = transfer.FromSteamId;
		var to = transfer.ToSteamId;
		if (id == 0)
		{
			return;
		}

		if (from != 0 && from != local && from != to)
		{
			RemoveOwnedRow(from, id, "transferred to another player.");
		}

		if (to == local || transfer.Destination == PlayerInventoryDestination.Drop || !_cloneData.TryGetValue(to, out var data))
		{
			return;
		}

		var destination = data.Items;
		if (transfer.TargetParentItemId != 0)
		{
			var parent = ItemDestinationResolver.FindCarriedItem(data.Items, transfer.TargetParentItemId);
			if (parent is null)
			{
				return;
			}

			destination = parent.Contents;
		}

		// A carried update may already have arrived. Keep one copy at the committed destination.
		CarriedItemUseTree.Remove(data.Items, id);
		if (transfer.OccupantId != 0)
		{
			CarriedItemUseTree.Remove(data.Items, transfer.OccupantId);
		}

		var item = PlayerInteractionKernelCodec.ToCharacterItem(transfer.Item);
		destination.Add(item);
		RemoveMovedDescendantDuplicates(data.Items, item);
		HeadMouthRule.Refresh(data);
		CloneSnapshotUpdated?.Invoke(to);
	}

	/// <summary>
	/// A carried-sync event is a subtree fact: when it updates a parent with
	/// contents, any item that now lives inside that subtree must be removed
	/// from its previous fact-table position. Without this prune an event that
	/// moves a bottle into a carried container leaves the old top-level copy in
	/// the table too, so the clone renders the same item in both places until
	/// the next full snapshot replaces the tree and the divergence monitor
	/// reports a missed event.
	/// </summary>
	private static void RemoveMovedDescendantDuplicates(List<CharacterItemMsg> entries, CharacterItemMsg updated)
	{
		if (updated.Contents.Count == 0)
		{
			return;
		}

		var movedIds = CollectDescendantIds(updated);
		if (movedIds.Count == 0)
		{
			return;
		}

		RemoveDuplicateEntries(entries, movedIds, updated.InstanceId);
	}

	private static void RemoveDuplicateEntries(
		List<CharacterItemMsg> entries,
		HashSet<ulong> movedIds,
		ulong keepRootId)
	{
		for (var i = entries.Count - 1; i >= 0; i--)
		{
			var entry = entries[i];
			if (entry.InstanceId == keepRootId)
			{
				// The updated subtree is the authoritative new location; keep
				// it and do not prune its own newly placed contents.
				continue;
			}

			if (entry.InstanceId != 0 && movedIds.Contains(entry.InstanceId))
			{
				entries.RemoveAt(i);
				continue;
			}

			RemoveDuplicateEntries(entry.Contents, movedIds, keepRootId);
		}
	}

	private static HashSet<ulong> CollectDescendantIds(CharacterItemMsg parent)
	{
		var ids = new HashSet<ulong>();
		foreach (var child in parent.Contents)
		{
			if (child.InstanceId != 0)
			{
				ids.Add(child.InstanceId);
			}

			ids.UnionWith(CollectDescendantIds(child));
		}

		return ids;
	}

	/// <summary>Recursive content-tree equality for the divergence monitor:
	/// same instance-id set at every level, order-insensitive. A nested-content
	/// move that only an event may change shows up here when the 1 Hz snapshot
	/// carried it instead.</summary>
	private static bool ContentsEquivalent(CharacterItemMsg a, CharacterItemMsg b)
	{
		var aIds = a.Contents.Where(c => c.InstanceId != 0).Select(c => c.InstanceId).ToHashSet();
		var bIds = b.Contents.Where(c => c.InstanceId != 0).Select(c => c.InstanceId).ToHashSet();
		if (!aIds.SetEquals(bIds))
		{
			return false;
		}

		foreach (var aContent in a.Contents)
		{
			if (aContent.InstanceId == 0)
			{
				continue;
			}

			var bContent = b.Contents.FirstOrDefault(c => c.InstanceId == aContent.InstanceId);
			if (bContent is null || !ContentsEquivalent(aContent, bContent))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// An enemy bite arrived (the dedicated event — never the 1 Hz snapshot):
	/// update the victim's fact-table entry (the bitten limb + the body's
	/// venom/adrenaline/happiness, exact rebuild) and re-render its clone. A
	/// victim with no snapshot yet is skipped — the next snapshot carries it.
	/// </summary>
	internal void ApplyEnemyBite(EnemyBiteMsg msg)
	{
		if (!_cloneData.TryGetValue(msg.VictimSteamId, out var data))
		{
			_log.LogInformation("[EnemyBite] no snapshot for victim {Victim} yet — the 1 Hz snapshot will carry the bite.", msg.VictimSteamId);
			return;
		}

		EnemyTerminalStateApplier.ApplyBite(data, msg);
		HeadMouthRule.Refresh(data);
		_log.LogInformation("[EnemyBite] applied to {Victim}'s limb {Limb}.", msg.VictimSteamId, msg.Limb.Index);
		CloneSnapshotUpdated?.Invoke(msg.VictimSteamId);
	}

	/// <summary>
	/// A crystal lunge arrived (the dedicated event — never the 1 Hz snapshot):
	/// update the victim's fact-table entry (the hit limb + adrenaline/stamina,
	/// exact rebuild) and re-render its clone. A victim with no snapshot yet is
	/// skipped — the next snapshot carries it.
	/// </summary>
	internal void ApplyEnemyLunge(EnemyLungeMsg msg)
	{
		if (!_cloneData.TryGetValue(msg.VictimSteamId, out var data))
		{
			_log.LogInformation("[EnemyLunge] no snapshot for victim {Victim} yet — the 1 Hz snapshot will carry the lunge.", msg.VictimSteamId);
			return;
		}

		EnemyTerminalStateApplier.ApplyLunge(data, msg);
		HeadMouthRule.Refresh(data);
		_log.LogInformation("[EnemyLunge] applied to {Victim}'s limb {Limb}.", msg.VictimSteamId, msg.Limb.Index);
		CloneSnapshotUpdated?.Invoke(msg.VictimSteamId);
	}

	/// <summary>
	/// An enemy-proximity side effect arrived (the dedicated event — never the
	/// 1 Hz snapshot): update the victim's fact-table entry (the kind-specific
	/// body fields, exact rebuild) and re-render its clone. A victim with no
	/// snapshot yet is skipped — the next snapshot carries the effect.
	/// </summary>
	internal void ApplyEnemyEffect(EnemyEffectMsg msg)
	{
		if (!_cloneData.TryGetValue(msg.VictimSteamId, out var data))
		{
			_log.LogInformation("[EnemyEffect] no snapshot for victim {Victim} yet — the 1 Hz snapshot will carry the effect.", msg.VictimSteamId);
			return;
		}

		EnemyTerminalStateApplier.ApplyEffect(data, msg);
		HeadMouthRule.Refresh(data);
		_log.LogInformation("[EnemyEffect] applied {Kind} to {Victim}.", msg.Kind, msg.VictimSteamId);
		CloneSnapshotUpdated?.Invoke(msg.VictimSteamId);
	}

	/// <summary>
	/// An authoritative medical-operation progress/terminal state arrived for a
	/// remote owner: update the fact-table health/limbs so the remote WoundView
	/// display and clone renderer see the live progression instead of the last
	/// 1 Hz snapshot. The full snapshot remains the fallback.
	/// </summary>
	internal void ApplyMedicalState(ulong owner, CharacterHealthMsg? health, IReadOnlyList<CharacterLimbMsg>? limbs)
	{
		if (!_cloneData.TryGetValue(owner, out var data))
		{
			data = new CharacterDataMsg { OwnerSteamId = owner };
			_cloneData[owner] = data;
		}

		if (health is not null)
		{
			data.Health = health;
		}

		if (limbs is not null)
		{
			data.Limbs = [.. limbs];
		}

		HeadMouthRule.Refresh(data);
		CloneSnapshotUpdated?.Invoke(owner);
	}

	/// <summary>Show the host's settled state without applying injury rules a second time.</summary>
	internal void ApplyLimbStateEvent(ulong owner, LimbStateEventMsg msg)
	{
		if (!_cloneData.TryGetValue(owner, out var data))
		{
			_log.LogInformation("[LimbEvent] no snapshot for owner {Owner} yet — the 1 Hz snapshot will carry the change.", owner);
			return;
		}

		RemoteCharacterPresentation.ApplyBody(data, msg);
		if (_limbs.TryLog(0, Environment.TickCount, out var count))
		{
			_log.LogInformation("[LimbEvent] applied {Limbs} limbs to {Owner}; {Count} other updates.", msg.Limbs.Count, owner, count);
		}
		else
		{
			_log.LogDebug("[LimbEvent] applied {Limbs} limbs to {Owner} sequence={Sequence}.", msg.Limbs.Count, owner, msg.OwnerSequence);
		}
		CloneSnapshotUpdated?.Invoke(owner);
	}

	/// <summary>Compare before replacing: an event in flight can also account for a difference.</summary>
	internal void ApplySnapshot(ulong owner, CharacterDataMsg data)
	{
		if (_cloneData.TryGetValue(owner, out var prev))
		{
			WarnOnDivergence(owner, prev, data);
		}

		_cloneData[owner] = data;
		CloneSnapshotUpdated?.Invoke(owner);
	}

	/// <summary>Instance-matched comparison between the fact table (event-driven)
	/// and the incoming snapshot — every carried fact that changes through
	/// operations must arrive as an event (use/slot/wear/pickup/drop); a
	/// snapshot carrying a change the fact table never saw means the event chain
	/// missed it and the 1 Hz snapshot covered it up. User rule: an event that
	/// relies on the timed snapshot is a logic gap and must be loud. Compared
	/// signals: new entries (a pickup without an event), vanished entries (a
	/// drop without an event), the slot (moves/wears) and the flashlight state
	/// (uses) — the carried facts that change exclusively through operations.
	/// Condition is NOT compared (decay moves it on its own, every snapshot
	/// would false-positive), and neither are ammo/charges (their drains ride
	/// operations that are local-compute by design — the snapshot is their
	/// legitimate channel). A change whose event is still in flight trips the
	/// warning too — exactly the trace you want when hunting a missed event.
	/// The arbitration's corrections do NOT cover this: they compare a REPORT
	/// against the authoritative record — a report that never arrives has
	/// nothing to correct, so the snapshot compare is the only observer.</summary>
	private void WarnOnDivergence(ulong owner, CharacterDataMsg prev, CharacterDataMsg next)
	{
		foreach (var item in next.Items)
		{
			if (item.InstanceId == 0)
			{
				continue; // unbound — nothing to compare against
			}

			var old = prev.Items.FirstOrDefault(i => i.InstanceId == item.InstanceId);
			if (old is null)
			{
				// The fact table never saw this carried item — it entered the
				// inventory without a pickup event (the arbitration's correction
				// only fires when the report arrives; a missing report has
				// nothing to correct, the snapshot carried it silently). The
				// starting supplies are exempt: their self-assigned ids merge
				// into the fact table the moment the guest's carried-inventory
				// report arrives (ApplyCarriedInventory) — a snapshot racing it
				// still reads as an id binding, which is a known, logged channel.
				_log.LogWarning("[CharSync] divergence for {Owner}'s {Type} (id {ItemId}): a new carried item the fact table never saw — a pickup without an event sync (the 1 Hz snapshot carried it).",
					owner, item.ItemId, item.InstanceId);
				continue;
			}

			if (old.SlotIndex != item.SlotIndex)
			{
				_log.LogWarning("[CharSync] divergence for {Owner}'s {Type} (id {ItemId}): slot {Old} → {New} — a carried move without an event sync (the 1 Hz snapshot carried it).",
					owner, item.ItemId, item.InstanceId, old.SlotIndex, item.SlotIndex);
			}

			if (UseState(old) != UseState(item))
			{
				_log.LogWarning("[CharSync] divergence for {Owner}'s {Type} (id {ItemId}): flashlight state {Old} → {New} — a use without an event sync (the 1 Hz snapshot carried it).",
					owner, item.ItemId, item.InstanceId, UseState(old), UseState(item));
			}

			if (!ContentsEquivalent(old, item))
			{
				_log.LogWarning("[CharSync] divergence for {Owner}'s {Type} (id {ItemId}): nested container contents changed without an event sync (the 1 Hz snapshot carried it).",
					owner, item.ItemId, item.InstanceId);
			}
		}

		// A carried item the snapshot no longer has — it left the inventory
		// without a drop event (same correction-blind spot as the pickup).
		foreach (var old in prev.Items)
		{
			if (old.InstanceId == 0 || next.Items.Any(i => i.InstanceId == old.InstanceId))
			{
				continue;
			}

			_log.LogWarning("[CharSync] divergence for {Owner}'s {Type} (id {ItemId}): left the inventory without an event sync (the 1 Hz snapshot carried it).",
				owner, old.ItemId, old.InstanceId);
		}

		// Limb latches (broken/dismembered/dislocated) change exclusively
		// through the dedicated limb-state event — a snapshot carrying a latch
		// change the fact table never saw means the event chain missed it. Only
		// compared where BOTH snapshots have the limb (a snapshot seeded with
		// items only has no limbs yet — that is a first snapshot, not a
		// divergence), and never the continuous values (bleed/skin/muscle decay
		// on their own — they are the snapshot's legitimate channel, like item
		// condition).
		foreach (var limb in next.Limbs)
		{
			var old = prev.Limbs.FirstOrDefault(l => l.Index == limb.Index);
			if (old is null)
			{
				continue;
			}

			if (old.Broken != limb.Broken)
			{
				_log.LogWarning("[CharSync] divergence for {Owner}'s limb {Limb}: broken {Old} → {New} — a break/mend without an event sync (the 1 Hz snapshot carried it).",
					owner, limb.Index, old.Broken, limb.Broken);
			}

			if (old.Dismembered != limb.Dismembered)
			{
				_log.LogWarning("[CharSync] divergence for {Owner}'s limb {Limb}: dismembered {Old} → {New} — a dismember without an event sync (the 1 Hz snapshot carried it).",
					owner, limb.Index, old.Dismembered, limb.Dismembered);
			}

			if (old.Dislocated != limb.Dislocated)
			{
				_log.LogWarning("[CharSync] divergence for {Owner}'s limb {Limb}: dislocated {Old} → {New} — a dislocate/relocate without an event sync (the 1 Hz snapshot carried it).",
					owner, limb.Index, old.Dislocated, limb.Dislocated);
			}
		}
	}

	/// <summary>The CustomItemBehaviour.state value (flashlight modes — the
	/// carried state that changes exclusively through uses), or 0 when the item
	/// has no such component.</summary>
	private static int UseState(CharacterItemMsg item)
	{
		var behaviour = item.Components.FirstOrDefault(c => c.TypeName == nameof(CustomItemBehaviour));
		return behaviour?.Fields.FirstOrDefault(f => f.Name == "state")?.IntValue ?? 0;
	}
}
