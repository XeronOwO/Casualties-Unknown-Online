using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.Application.Kernel;
using CasualtiesUnknownOnline.GameState;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// Host-side item ownership arbitration: the transfer table (which items each
/// guest currently owns — entries taken from the world table at pickup, so the
/// host always has the authoritative state of what a guest carries,
/// independent of the character-data snapshot the guest reports) plus the
/// owner/fact helpers for the surviving accept-first flows. The legacy wire
/// correction/destroy sends were removed with Phase C; kernel batches now carry
/// all confirmed facts.
/// </summary>
public sealed class ItemArbitration(
	ISessionControl session,
	ItemKernelAuthority kernelAuthority,
	RefusedItemCreations refusedCreations,
	ILogger<ItemArbitration> log) : ISessionReset
{
	private readonly ISessionControl _session = session;
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;
	private readonly ILogger<ItemArbitration> _log = log;

	/// <summary>
	/// The transfer table (host only): which items each guest currently owns.
	/// Every arbitrated action moves/updates entries here — the entry is TAKEN
	/// from the world table at pickup (the host's own data, never the picker's
	/// claim). Used for action evidence checks, corrections and the reconnect
	/// restore merge. Session-scoped and layer-spanning: a guest's carried
	/// items survive layer changes and disconnects (reconnect recovery).
	/// </summary>
	private readonly Dictionary<ulong, Dictionary<ulong, WorldItem>> _transferred = [];

	/// <summary>Guest side: the host's authoritative item state arrived (our action-report evidence diverged) — the adapter applies it.</summary>
	public event Action<CharacterItemMsg>? ItemCorrectionReceived;

	/// <summary>
	/// Host only: whether the item is currently recorded as owned by the guest
	/// (the transfer table). The duplicate-pickup-report guard: a pickup report
	/// for an item the sender ALREADY owns is a retransmission (the transfer
	/// took the item out of the world table), never a rejection — the same
	/// idempotency family as the spawn/drop duplicate guards.
	///
	/// <para>
	/// The table is a DERIVED view — `RebuildCarriedTableFromKernel` rebuilds it from the kernel's Carried rows after every committed
	/// batch, so this answer and `ItemService.OwnsCarriedItem` cannot disagree. Production asks the rows
	/// (`CraftSyncService.ApplyGuestReport`); this method survives for the acceptance recipes that read the table by name, and for the
	/// guard's own log line (ticket item-custody-single-authority, stage 4).
	/// </para>
	/// </summary>
	public bool IsTransferredToGuest(ulong guest, ulong itemId) =>
		_transferred.TryGetValue(guest, out var owned) && owned.ContainsKey(itemId);

	/// <summary>
	/// Host only: an item was destroyed while owned (consumed as a crafting
	/// material, loaded into a mag, decayed to zero) — it leaves the transfer
	/// table. Without this the ghost entry outlives the item: the reconnect
	/// restore merge resurrects a destroyed item into the guest's inventory.
	/// Idempotent (absent = no-op); returns whether an entry was removed.
	/// </summary>
	public bool RemoveTransferred(ulong guest, ulong itemId)
	{
		if (_transferred.TryGetValue(guest, out var owned) && owned.Remove(itemId))
		{
			_log.LogInformation("Item {ItemId} destroyed while owned by {Guest} — removed from the transfer table.", itemId, guest);
			return true;
		}

		return false;
	}

	/// <summary>
	/// Phase C projection entry: rebuild the transfer table from the
	/// authoritative kernel carried facts. The kernel is the single source of
	/// truth for carried ownership; this method is called after each external
	/// wire-command batch so the legacy transfer cache converges without
	/// duplicating authority.
	/// </summary>
	public void RebuildCarriedTableFromKernel()
	{
		var rebuilt = new Dictionary<ulong, Dictionary<ulong, WorldItem>>();
		var rows = _kernelAuthority.QueryItems();
		KernelItemTree? tree = null;
		foreach (var item in rows.Values)
		{
			if (item.Location.Kind != ItemLocationKind.Carried)
			{
				continue;
			}

			var owner = item.Location.Owner.Value;
			if (!rebuilt.TryGetValue(owner, out var owned))
			{
				rebuilt[owner] = owned = [];
			}

			owned[item.Identity.InstanceId] = new WorldItem(
				item.Identity.InstanceId,
				(tree ??= new KernelItemTree(rows)).Project(item),
				default,
				default,
				0,
				0f,
				false);
		}

		_transferred.Clear();
		foreach (var pair in rebuilt)
		{
			_transferred[pair.Key] = pair.Value;
		}

		_log.LogDebug("Rebuilt transfer table from kernel: {Owners} owner(s), {Items} item(s).",
			_transferred.Count, _transferred.Values.Sum(o => o.Count));
	}

	/// <summary>
	/// Session ended (host exit, lobby switch): the transfer table is
	/// session-scoped — entries never leak into another lobby's run. The host
	/// session survives a guest leaving, so same-session reconnect merges keep
	/// their table. Unlike <see cref="ClearTransferred"/> this has no role
	/// gate: the session is already inactive when the teardown event fires.
	/// </summary>
	public void ResetSessionState()
	{
		var entries = _transferred.Values.Sum(owned => owned.Count);
		_transferred.Clear();
		_log.LogInformation("Session ended — cleared the transfer table ({Entries} entries).", entries);
	}

	/// <summary>
	/// Host only: a NEW run started — the previous run's transfer entries are
	/// void (they belonged to the old world's items). Without this the stale
	/// entries outlive the run: the reconnect restore merge resurrects the old
	/// run's items into the new run's inventory (observed: the sandbox run's
	/// rifle mags landed on the floor of the next run, and the restore
	/// overwrote the new run's starting supplies — #192).
	/// </summary>
	public void ClearTransferred()
	{
		if (_session.Role != SessionRole.Host)
		{
			return;
		}

		var entries = _transferred.Values.Sum(owned => owned.Count);
		_transferred.Clear();
		_log.LogInformation("New run — cleared the transfer table ({Entries} entries).", entries);
	}

	/// <summary>
	/// Commit a retained ingredient and record the outer root for the final projection.
	/// A child can still name a former owner after its bag changed hands.
	/// </summary>
	private void AdoptCraftChange(ulong owner, CharacterItemMsg evidence, HashSet<ulong> roots)
	{
		var id = evidence.InstanceId;
		if (_kernelAuthority.FindItem(id) is not { } row)
		{
			// A digest only names its children. Their full registration belongs to the inventory report.
			if (id != 0 && evidence.SlotIndex != -1 && TryAdoptCarried(owner, evidence))
			{
				roots.Add(id);
			}
			return;
		}
		if (ItemLocationChain.CarriedRootOf(row, _kernelAuthority.FindItem) is not { } root || root.Location.Owner.Value != owner)
		{
			return;
		}
		// A reported landing can fill a missing slot, never move an already placed item.
		if (row.Location.Kind == ItemLocationKind.Contained || row.Data.SlotIndex != -1)
		{
			evidence.SlotIndex = row.Data.SlotIndex;
		}
		if (_kernelAuthority.TryUpdateState(owner, id, evidence, out _, out _))
		{
			roots.Add(root.Identity.InstanceId);
		}
	}

	/// <summary>Guest side: the host's authoritative item state arrived — surface it for the adapter to apply.</summary>
	public void FireCorrectionReceived(CharacterItemMsg item)
	{
		_log.LogInformation("Item correction received: {ItemId} (Instance {InstanceId}).", item.ItemId, item.InstanceId);
		ItemCorrectionReceived?.Invoke(item);
	}

	/// <summary>
	/// True when the id appears inside any world-table entry's contents
	/// (recursive) — the item travels INSIDE a container entry, not as an
	/// independent world item. A pickup report of that id is then not "unknown":
	/// the container's own transfer carries the item, and refusing it would
	/// yank the content out of the picker's bag (a bag with contents picked up
	/// came back empty — the host's refusal rolled each content back into the
	/// world).
	/// </summary>
	public bool IsContainedInEntry(ulong itemId, IReadOnlyDictionary<ulong, WorldItem> worldItems)
	{
		foreach (var entry in worldItems.Values)
		{
			if (ContentsContain(entry.Item, itemId))
			{
				return true;
			}
		}

		return false;
	}

	private static bool ContentsContain(CharacterItemMsg item, ulong itemId) =>
		item.Contents.Any(c => c.InstanceId == itemId || ContentsContain(c, itemId));

	/// <summary>
	/// Host only: a guest's carried inventory with self-assigned ids arrived
	/// (its local generation finished — the starting supplies and worn items).
	/// Registered in the transfer table so the guest's use/slot reports
	/// arbitrate normally — the authoritative record the accept-with-correction
	/// path checks against. REGISTRATION-ONLY, because the report is absolute
	/// and repeatable by design (a swallowed frame is healed by a later one, see
	/// <see cref="CarriedInventoryReportSchedule"/>): an id the table already
	/// holds keeps its entry exactly as it is — that entry is the arbitrated
	/// record (a cross-player heal may have consumed part of its condition), and
	/// a repeat must never roll it back. An id the kernel does not accept as
	/// this guest's carried item is not inserted either: the kernel is the
	/// carried-ownership authority, so an id it places with another guest, still
	/// in the world, or has already terminated is a divergence (or a stale
	/// capture), never a second registration.
	/// </summary>
	public IReadOnlyList<CharacterItemMsg> RegisterCarried(ulong guest, IReadOnlyList<CharacterItemMsg> items)
	{
		var roots = new HashSet<ulong>();
		RegisterRoots(guest, items, roots);
		return ProjectCarried(guest, roots);
	}

	/// <summary>
	/// Reconcile one explicit world-entry carried-set boundary. The statement is
	/// complete only at that edge, so rows still carried by <paramref name="owner"/>
	/// but absent from the recursive set are stale handover rows and may be
	/// terminally retired. Periodic registration repeats deliberately do not call
	/// this method.
	/// </summary>
	internal int ReconcileMissingCarried(ulong owner, IReadOnlyList<CharacterItemMsg> items, ulong actor)
	{
		var present = new HashSet<ulong>();
		foreach (var item in items)
		{
			CollectIds(item, present);
		}

		var retired = 0;
		var rows = _kernelAuthority.QueryItems().Values.ToArray();
		foreach (var row in rows)
		{
			if (row.Identity.InstanceId == 0 || present.Contains(row.Identity.InstanceId)
				|| row.Location.Kind is not (ItemLocationKind.Carried or ItemLocationKind.Contained)
				|| ItemLocationChain.HolderOf(row, _kernelAuthority.FindItem) != owner)
			{
				continue;
			}

			if (_kernelAuthority.TryDestroy(actor, row.Identity.InstanceId, TerminalKind.Destroyed, out _, out var rejection))
			{
				retired++;
				_log.LogInformation("Carried boundary retired stale item {ItemId} from {Owner}: the complete carried set no longer names it.", row.Identity.InstanceId, owner);
			}
			else
			{
				_log.LogWarning("Carried boundary could not retire stale item {ItemId} from {Owner}: {Reason}.", row.Identity.InstanceId, owner, rejection?.Message ?? rejection?.Reason.ToString());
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

	private void RegisterRoots(ulong guest, IReadOnlyList<CharacterItemMsg> items, HashSet<ulong> roots)
	{
		foreach (var item in items)
		{
			if (item.InstanceId == 0 || !roots.Add(item.InstanceId) || !TryAdoptCarried(guest, item))
			{
				continue;
			}
			AdoptCarriedContents(guest, item);
		}
	}

	private List<CharacterItemMsg> ProjectCarried(ulong guest, HashSet<ulong> roots)
	{
		if (!_transferred.TryGetValue(guest, out var owned))
		{
			_transferred[guest] = owned = [];
		}
		// Each adoption may replace the read model. Project once after the last commit.
		var accepted = new List<CharacterItemMsg>(roots.Count);
		KernelItemTree? tree = null;
		foreach (var id in roots)
		{
			if (_kernelAuthority.FindItem(id) is not { } row || row.Location != ItemLocation.Carried(new ActorId(guest)))
			{
				continue;
			}
			var committed = (tree ??= new KernelItemTree(_kernelAuthority.QueryItems())).Project(row);
			owned[id] = new WorldItem(id, committed, default, default, 0, 0f, false);
			accepted.Add(committed);
		}
		return accepted;
	}

	/// <summary>
	/// Commit the operation before projecting each affected pack once. Only product
	/// destinations belong in the relay. Peers already project the changed rows.
	/// </summary>
	internal List<CharacterItemMsg> CommitCraftInventory(ulong owner, CraftReportMsg report, HashSet<ulong> roots)
	{
		foreach (var entry in report.Entries)
		{
			if (entry.Disposition == CraftEntryDisposition.Changed && entry.ApplyKind == CraftApplyKind.None)
			{
				AdoptCraftChange(owner, entry.Item, roots);
			}
		}
		if (report.Products.Count == 0)
		{
			return roots.Count == 0 ? [] : ProjectCarried(owner, roots);
		}
		var destinations = new HashSet<ulong>();
		RegisterRoots(owner, report.Products, destinations);
		roots.UnionWith(destinations);
		var affected = ProjectCarried(owner, roots);
		report.Products = affected.FindAll(item => destinations.Contains(item.InstanceId));
		return affected;
	}

	/// <summary>
	/// Host only: adopt ONE unknown carried id out of a registration — the kernel
	/// decides. An id the kernel does not know is spawned as this guest's carried
	/// item (the registration is the fact source for the guest's own starting
	/// supplies); an id the kernel already carries for this guest needs no kernel
	/// change at all (only the table entry was missing); anything else — another
	/// owner, the world table, Terminal — is refused, because an absolute
	/// re-report must never resurrect a terminal fact or hand one item to two
	/// guests.
	/// </summary>
	private bool TryAdoptCarried(ulong guest, CharacterItemMsg item)
	{
		var current = _kernelAuthority.FindItem(item.InstanceId);
		if (current is null)
		{
			if (refusedCreations.TryGet(item.InstanceId, out _))
			{
				return false;
			}
			if (_kernelAuthority.TrySpawnCarried(guest, item.InstanceId, item.ItemId, item, out _, out var rejection))
			{
				return true;
			}

			_log.LogWarning("Carried registration of item {ItemId} for {Guest} was refused by the kernel: {Reason}.",
				item.InstanceId, guest, rejection?.Reason);
			return false;
		}

		if (current.Value.Location.Kind == ItemLocationKind.Carried && current.Value.Location.Owner.Value == guest)
		{
			return true;
		}

		_log.LogInformation("Carried registration of item {ItemId} for {Guest} ignored — the kernel already holds it as {Kind}{Owner}.",
			item.InstanceId, guest, current.Value.Location.Kind,
			current.Value.Location.Kind == ItemLocationKind.Carried ? $" of {current.Value.Location.Owner.Value}" : string.Empty);
		return false;
	}

	/// <summary>
	/// The statement's CONTENTS: a carried container's children are rows of their own
	/// (the kernel embeds no contents — each contained item is its own state), so a
	/// registered container has to bring them or this host holds the bag and not what
	/// is in it. The capture is recursive by construction
	/// (<c>ItemStateCodec.CaptureItem</c>), the ids are the member's own, and the
	/// report is absolute — but this half stays REGISTRATION-ONLY like the root: only
	/// a child this host does not know is created (inside that parent, owned by the
	/// registering member), an id it already holds is left exactly as it is. An item
	/// created here is one this host has now JUDGED, which is what a later use report
	/// on it depends on (the creation-before-operation invariant, and the bound that
	/// stops a report creating what the statement never carried).
	/// </summary>
	private void AdoptCarriedContents(ulong guest, CharacterItemMsg parent)
	{
		if (parent.Contents.Count == 0)
		{
			return;
		}

		// The parent has to be a row this member owns — the statement speaks for what THIS
		// member carries. Without this line a registration could hang a new item off
		// somebody else's row by naming that row as the parent: `DecideSpawn`'s contained
		// arm only checks that the parent exists and is not terminal, and this path calls
		// the kernel directly (the admission seam is not on it). The check is the receiver's
		// own record, never the report's claim.
		if (!OwnsRow(guest, parent.InstanceId))
		{
			_log.LogWarning("Carried registration for {Guest} named contents of item {ParentId}, which this kernel does not record as that member's own — the contents are not adopted.",
				guest, parent.InstanceId);
			return;
		}

		var adopted = 0;
		foreach (var child in parent.Contents)
		{
			if (child.InstanceId == 0 || refusedCreations.TryGet(child.InstanceId, out _))
			{
				continue;
			}
			if (_kernelAuthority.FindItem(child.InstanceId) is null)
			{
				if (_kernelAuthority.TrySpawn(
					guest,
					new ItemIdentity(child.InstanceId, child.ItemId),
					ItemLocation.Contained(new ActorId(guest), parent.InstanceId),
					child,
					out _,
					out var rejection))
				{
					adopted++;
				}
				else
				{
					_log.LogWarning("Carried registration of content item {ItemId} inside {ParentId} for {Guest} was refused by the kernel: {Reason}.",
						child.InstanceId, parent.InstanceId, guest, rejection?.Reason);
				}
			}

			AdoptCarriedContents(guest, child);
		}

		if (adopted > 0)
		{
			_log.LogInformation("Registered {Count} content item(s) inside carried container {ParentId} of {Guest}.", adopted, parent.InstanceId, guest);
		}
	}

	/// <summary>Whether the kernel records this id as the member's own (carried, contained or installed). A world row has no owner and fails.</summary>
	private bool OwnsRow(ulong guest, ulong itemId) =>
		_kernelAuthority.FindItem(itemId) is { } row && ItemLocationChain.HolderOf(row, _kernelAuthority.FindItem) == guest;

	// ===== Host-only surface =====

	/// <summary>
	/// Host only: adopt a carried item into a guest's transfer table (a
	/// cross-player transfer result — the recipient now owns it). The item is a
	/// carried fact, so it has no world position/velocity; the same entry shape
	/// as RegisterCarried. Slot is deliberately NOT chosen here — the owner's
	/// local slot is its own fact and the next slot/character report carries it.
	/// </summary>
	public void AdoptTransferredItem(ulong guest, ulong itemId, CharacterItemMsg item)
	{
		if (!_transferred.TryGetValue(guest, out var owned))
		{
			_transferred[guest] = owned = [];
		}

		item.InstanceId = itemId;
		if (_kernelAuthority.FindItem(itemId) is null)
		{
			_kernelAuthority.TrySpawnCarried(guest, itemId, item.ItemId, item, out _, out _);
		}
		else
		{
			_kernelAuthority.TryTransfer(guest, itemId, new ActorId(guest), item, out _, out _);
		}

		owned[itemId] = new WorldItem(itemId, item, default, default, 0, 0f, false);
		_log.LogInformation("Item {ItemId} adopted into {Guest}'s transfer table (cross-player transfer).", itemId, guest);
	}

	/// <summary>Host only: remove a carried item from a guest's transfer table (cross-player transfer source).</summary>
	public void RemoveTransferredItem(ulong guest, ulong itemId) =>
		RemoveTransferred(guest, itemId);

	/// <summary>
	/// Host only: record an item in a guest's transfer table when the KERNEL has already
	/// put it there — the removal family's hand-over, whose relocation IS the kernel fact
	/// (applied → carried by the operator) and whose table row is the reconnect/arbitration
	/// record. Deliberately not <see cref="AdoptTransferredItem"/>: that one issues its own
	/// transfer for an id the kernel does not carry yet, and re-transferring a row the
	/// kernel has just moved to the same owner would be a second relocation for one
	/// gesture.
	/// </summary>
	public void RegisterTransferredItem(ulong guest, ulong itemId, CharacterItemMsg item)
	{
		if (!_transferred.TryGetValue(guest, out var owned))
		{
			_transferred[guest] = owned = [];
		}

		item.InstanceId = itemId;
		owned[itemId] = new WorldItem(itemId, item, default, default, 0, 0f, false);
		_log.LogInformation("Item {ItemId} recorded in {Guest}'s transfer table (host-side hand-over; the kernel already carries it).", itemId, guest);
	}

	/// <summary>
	/// Host only: replace a carried item's authoritative state in a guest's
	/// transfer table (a cross-player heal consumed part of the item's
	/// condition). The reconnect restore merges the transfer table over the
	/// snapshot, so leaving the old condition would resurrect the consumed
	/// amount after a disconnect.
	/// </summary>
	public void UpdateTransferredItem(ulong guest, ulong itemId, CharacterItemMsg item)
	{
		if (!_transferred.TryGetValue(guest, out var owned) || !owned.ContainsKey(itemId))
		{
			_log.LogWarning("Transfer-table update refused: {Guest} does not own item {ItemId}.", guest, itemId);
			return;
		}

		item.InstanceId = itemId;
		_kernelAuthority.TryUpdateState(guest, itemId, item, out _, out _);
		owned[itemId] = new WorldItem(itemId, item, default, default, 0, 0f, false);
		_log.LogInformation("Item {ItemId} updated in {Guest}'s transfer table (cross-player heal).", itemId, guest);
	}

	public IReadOnlyList<WorldItem> GetTransferredItems(ulong steamId)
		=> _transferred.TryGetValue(steamId, out var owned) ? [.. owned.Values] : [];

	// ===== Evidence check (still used by pure verdict tests) =====

	/// <summary>
	/// Compare the action-report evidence against the authoritative entry —
	/// PURE (no state, no sends, no logging): input message + entry, output the
	/// decision (<see cref="EvidenceVerdict"/>). Accept-with-correction: the
	/// action is never blocked, only its evidence is checked. Only what the
	/// digest CLAIMS is compared: an empty nested Contents level means "no
	/// claim" (the digest shape stops at ids), never "empty contents" — that is
	/// what keeps a one-level digest from reading as missing against a
	/// two-level authoritative entry.
	/// </summary>
	internal static EvidenceVerdict CheckEvidence(ulong itemId, CharacterItemMsg authoritative, CharacterItemMsg? evidence)
	{
		if (evidence == null)
		{
			return EvidenceVerdict.Match;
		}

		// The authoritative entry's primary key must always be the table key —
		// the correction's recipient locates its instance BY it (entries are
		// captured id-less; the key is only known at arbitration time).
		authoritative.InstanceId = itemId;

		var matched = ItemStateEquality.TopLevelMatches(evidence, authoritative);
		var missing = !ContentsMatch(evidence, authoritative, out var extra);
		return EvidenceVerdict.From(matched && !missing, extra);
	}

	/// <summary>
	/// Compare the evidence's contents against the authoritative entry's.
	/// Returns false when the authority has content ids the evidence does not
	/// claim (missing — the caller corrects); ids the evidence claims that the
	/// authority lacks are collected into extra (the caller destroys them).
	/// Nested levels are compared only where the evidence makes a claim.
	/// </summary>
	private static bool ContentsMatch(CharacterItemMsg evidence, CharacterItemMsg authoritative, out List<ulong> extra)
	{
		extra = [];
		var claimed = evidence.Contents.Where(c => c.InstanceId != 0).Select(c => c.InstanceId).ToHashSet();
		if (authoritative.Contents.Any(c => c.InstanceId != 0 && !claimed.Contains(c.InstanceId)))
		{
			return false;
		}

		foreach (var e in evidence.Contents)
		{
			if (e.InstanceId == 0)
			{
				continue;
			}

			var a = authoritative.Contents.FirstOrDefault(c => c.InstanceId == e.InstanceId);
			if (a == null)
			{
				extra.Add(e.InstanceId);
				continue;
			}

			if (e.Contents.Count == 0)
			{
				continue; // no nested claim — the digest stops at ids
			}

			if (!ContentsMatch(e, a, out var innerExtra))
			{
				return false;
			}

			extra.AddRange(innerExtra);
		}

		return true;
	}
}
