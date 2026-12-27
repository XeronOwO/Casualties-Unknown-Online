using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// The crafting domain (one operation = one report, end-to-end): a crafting
/// operation's complete terminal state arrives as ONE CraftReportMsg — the
/// consumed/changed materials and the products. The host classifies each entry
/// against its tables (CraftReportJudge), applies per verdict, stamps the
/// relay routing (OwnerSteamId + per-entry ApplyKind) and relays the WHOLE report (source
/// excluded — never decomposed into per-entry broadcasts). Accept-with-adopt,
/// never reject: the sender's consumption is irreversible, so untracked
/// entries are skipped with a warning (anti-cheat out of scope). A Destroyed
/// entry IS the destruction event for a carried row: the apply retires that
/// owner's clone fact-table row (host and relay receiver alike, and the host's
/// own craft retires its kernel row). Guests project world items from the
/// committed kernel batch, independently of the report's arrival order.
///
/// The recipe-unlock SET is this domain's absolute fact (sync-coverage audit
/// I6). The unlock is irreversible on the side that spent the blueprint and the
/// recipe table is a per-process static, so a swallowed report/relay or a member
/// that joined later left a crafting list short with nothing to heal it. The set
/// is read from the GAME's own table through <see cref="INativeWorldFacts"/> at
/// send time — never mirrored into a table of our own, which is what would
/// drift — and both halves use the same read: the host sends it on the
/// world-entry and 60 s repair groups, a guest reports its own on the shared
/// fallback cadence until the host's set carries it, and the host merges a
/// guest's set through the ordinary unlock path (apply + relay), so the host
/// stays the authority and there is still exactly one apply path.
/// </summary>
public sealed class CraftSyncService(
	ISessionControl session, PacketSender sender, ItemService items, ItemKernelAuthority kernelAuthority, ItemArbitration arbitration,
	ILogger<CraftSyncService> log, INativeWorldFacts? nativeWorldFacts = null) : ICraftControl, IDisposable
{
	private readonly ISessionControl _session = session;
	private readonly PacketSender _sender = sender;
	private readonly ItemService _items = items;
	private readonly ItemKernelAuthority _kernelAuthority = kernelAuthority;
	private readonly ItemArbitration _arbitration = arbitration;
	private readonly ILogger<CraftSyncService> _log = log;

	/// <summary>The destroyed rows' attribution and the host's own-row retirement (the rule lives in one place).</summary>
	private readonly CraftCarriedRowRetirement _carriedRows = new(session, kernelAuthority, log);

	private readonly RecipeKnowledgeSyncService _recipeKnowledge = new(session, sender, kernelAuthority, log, nativeWorldFacts);

	public event Action<int>? RecipeUnlockReceived
	{
		add => _recipeKnowledge.RecipeUnlockReceived += value;
		remove => _recipeKnowledge.RecipeUnlockReceived -= value;
	}

	public event Action<IReadOnlyList<int>>? RecipeUnlockSetReceived
	{
		add => _recipeKnowledge.RecipeUnlockSetReceived += value;
		remove => _recipeKnowledge.RecipeUnlockSetReceived -= value;
	}

	public event Action<ulong, IReadOnlyList<int>>? SharedRecipeVisibilityReceived
	{
		add => _recipeKnowledge.SharedRecipeVisibilityReceived += value;
		remove => _recipeKnowledge.SharedRecipeVisibilityReceived -= value;
	}

	public void ReportCraft(CraftReportMsg msg)
	{
		if (!_session.SessionActive)
		{
			return;
		}

		if (_session.Role == SessionRole.Host)
		{
			FireCraftReportReceived(_session.LocalSteamId, msg); // applies the world entries + relays
		}
		else
		{
			_sender.Send(_session.HostSteamId, NetMsg.CraftReport, msg);
		}
	}

	public void FireCraftReportReceived(ulong sender, CraftReportMsg msg)
	{
		if (_session.Role == SessionRole.Guest)
		{
			ApplyRelayed(msg);
			return;
		}

		// Capture the outer pack before consuming a nested ingredient severs its parent link.
		var sourcePouches = new HashSet<ulong>();
		foreach (var entry in msg.Entries)
		{
			entry.ApplyKind = CraftApplyKind.None;
			if (entry.Disposition == CraftEntryDisposition.Destroyed
				&& _kernelAuthority.FindItem(entry.Item.InstanceId) is { Location.Kind: ItemLocationKind.Contained } child
				&& ItemLocationChain.CarriedRootOf(child, _kernelAuthority.FindItem) is { } root && root.Location.Owner.Value == sender)
			{
				sourcePouches.Add(root.Identity.InstanceId);
			}
		}

		var ownReport = sender == _session.LocalSteamId;
		if (ownReport)
		{
			// The native craft suppressed individual destruction reports. Retire
			// consumed rows before adopting products that may share the same bag.
			foreach (var entry in msg.Entries)
			{
				var id = entry.Item.InstanceId;
				if (id == 0)
				{
					continue; // unbound — no table or row can hold it
				}

				if (!_items.IsWorldItemRegistered(id))
				{
					if (entry.Disposition == CraftEntryDisposition.Destroyed
						&& (_kernelAuthority.FindItem(id) is null || _carriedRows.IsOwnedBy(id, sender)))
					{
						_carriedRows.RetireOwnRow(id);
						_arbitration.RemoveTransferred(sender, id);
						entry.ApplyKind = CraftApplyKind.CarriedRetire; // the guests retire the HOST's clone fact row through the stamped route
					}

					continue;
				}

				if (entry.Disposition == CraftEntryDisposition.Destroyed)
				{
					_items.RemoveWorldItemLocal(id);
					entry.ApplyKind = CraftApplyKind.WorldDestroy;
				}
				else
				{
					_items.UpdateWorldItemState(id, entry.Item);
					entry.ApplyKind = CraftApplyKind.WorldCorrection;
				}
			}
		}
		else
		{
			ApplyGuestReport(sender, msg);
		}

		var affected = _arbitration.CommitCraftInventory(sender, msg, sourcePouches);
		if (!ownReport)
		{
			foreach (var root in affected)
			{
				_items.PublishCarriedSyncLocal(sender, root);
			}
		}

		msg.OwnerSteamId = sender; // the transport sender is the trusted fact — stamped for the relay's receivers
		if (ownReport)
		{
			_session.Broadcast(NetMsg.CraftReport, msg);
		}
		else
		{
			_session.BroadcastExcept(sender, NetMsg.CraftReport, msg);
		}
	}

	private void ApplyGuestReport(ulong sender, CraftReportMsg msg)
	{
		var entriesById = msg.Entries
			.Where(e => e.Item.InstanceId != 0)
			.GroupBy(e => e.Item.InstanceId)
			.ToDictionary(g => g.Key, g => g.First());
		var worldIds = entriesById.Keys.Where(_items.IsWorldItemRegistered).ToHashSet();
		// Asked of the authority: the transfer cache is rebuilt from these rows, so the answer is the same one, from the one source
		// (ticket item-custody-single-authority, stage 4 - the cache losing its identity role).
		var transferredIds = entriesById.Keys.Where(id => _items.OwnsCarriedItem(sender, id)).ToHashSet();

		foreach (var (id, verdict) in CraftReportJudge.Classify(msg, worldIds, transferredIds))
		{
			var entry = entriesById[id];
			// Contained ingredients have no top-level transfer row. Check their
			// actual holder before committing their destruction and relaying it.
			var attributed = verdict is CraftVerdict.TransferredRemove or CraftVerdict.UnknownSkip
				&& _carriedRows.IsOwnedBy(id, sender);
			if (attributed && _kernelAuthority.TryDestroy(sender, id, TerminalKind.Destroyed, out _, out _))
			{
				_arbitration.RemoveTransferred(sender, id);
				_items.RetireCarriedLocal(sender, id);
				entry.ApplyKind = CraftApplyKind.CarriedRetire;
				continue;
			}

			switch (verdict)
			{
				case CraftVerdict.WorldDestroy:
					_items.RemoveWorldItemLocal(id);
					entry.ApplyKind = CraftApplyKind.WorldDestroy;
					break;
				case CraftVerdict.TransferredRemove:
				case CraftVerdict.UnknownSkip:
					_log.LogWarning("[Crafting] could not retire item {ItemId} of {Sender}.", id, sender);
					break;
				case CraftVerdict.WorldChange:
					_items.UpdateWorldItemState(id, entry.Item);
					_items.FireCorrectionLocal(entry.Item);
					entry.ApplyKind = CraftApplyKind.WorldCorrection;
					break;
				case CraftVerdict.AdoptChange:
					// CommitCraftInventory handles both crafters after retirements.
					break;
			}
		}

		_log.LogInformation("[Crafting] {Kind} of {Sender}: {Entries} entries, {Products} product roots received.",
			msg.Kind, sender, msg.Entries.Count, msg.Products.Count);
	}

	/// <summary>The relay owns clone inventory changes. KernelBatchItemProjection owns world copies.</summary>
	private void ApplyRelayed(CraftReportMsg msg)
	{
		var worldEntries = 0;
		var carriedRetires = 0;
		var skipped = 0;
		foreach (var entry in msg.Entries)
		{
			var id = entry.Item.InstanceId;
			if (id == 0)
			{
				continue;
			}

			if (entry.ApplyKind is CraftApplyKind.WorldDestroy or CraftApplyKind.WorldCorrection)
			{
				worldEntries++;
			}
			else if (entry.Disposition == CraftEntryDisposition.Destroyed && entry.ApplyKind == CraftApplyKind.CarriedRetire)
			{
				_items.RetireCarriedLocal(msg.OwnerSteamId, id);
				carriedRetires++;
			}
			else if (entry.Disposition == CraftEntryDisposition.Destroyed)
			{
				skipped++;
			}
		}

		foreach (var product in msg.Products)
		{
			_items.PublishCarriedSyncLocal(msg.OwnerSteamId, product); // the crafter's clone gains the product
		}

		_log.LogInformation("[Crafting] {Kind} relay of {Sender}: {WorldEntries} world entries handled by the kernel, {CarriedRetires} carried retirement(s), {Skipped} skipped entry/entries, {Products} product(s) applied.",
			msg.Kind, msg.OwnerSteamId, worldEntries, carriedRetires, skipped, msg.Products.Count);
	}

	public void SendRecipeUnlock(int recipeIndex) => _recipeKnowledge.SendRecipeUnlock(recipeIndex);

	public void ReportSharedRecipeVisibility(IReadOnlyList<int> recipeIndexes) => _recipeKnowledge.ReportSharedRecipeVisibility(recipeIndexes);

	public void FireRecipeUnlockReceived(ulong sender, int recipeIndex) => _recipeKnowledge.FireRecipeUnlockReceived(sender, recipeIndex);

	public void SendRecipeUnlockSnapshot(ulong targetSteamId) => _recipeKnowledge.SendRecipeUnlockSnapshot(targetSteamId);

	public void SendRecipeUnlockSetToHost() => _recipeKnowledge.SendRecipeUnlockSetToHost();

	public void PumpRecipeUnlockFallback(long nowMs) => _recipeKnowledge.PumpRecipeUnlockFallback(nowMs);

	public void FireRecipeUnlockSnapshotReceived(ulong sender, ulong runEpoch, IReadOnlyList<int> recipeIndexes, IReadOnlyList<int> sharedRecipeIndexes) =>
		_recipeKnowledge.FireRecipeUnlockSnapshotReceived(sender, runEpoch, recipeIndexes, sharedRecipeIndexes);

	public void Dispose() => _recipeKnowledge.Dispose();
}
