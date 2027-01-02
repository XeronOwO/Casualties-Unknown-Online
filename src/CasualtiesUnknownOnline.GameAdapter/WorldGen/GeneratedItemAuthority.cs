using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.WorldGen;

/// <summary>
/// Generation-item authority (host side of the world-gen item sync): when a
/// world generation finishes, the host assigns an instance id to every
/// generation-time item — the ground items (bandages, corpse loot, oil pipes,
/// … — created inside WorldPlaceEntities / CorpseScript.Start, which the
/// IsGenerating guard keeps out of the item domain), registers them in the authoritative table and
/// broadcasts the full set as one snapshot. The guests bind their local copies
/// to the host's ids or materialize the host's version; a divergent local copy
/// is destroyed. Without this, every side allocates its own id when a
/// generated item first enters the domain (picked up) — two sides, two ids,
/// one object: the pickup race (host "unknown item" refusals, duplicate
/// materializations).
///
/// Generation is isolated unconditionally (solo too), so the enumeration runs
/// for solo/host alike: a solo-turned-lobby host already has the table
/// populated and a late joiner receives the items via the ordinary snapshot
/// (SendItemSnapshot) — no special "solo → lobby" backfill path exists.
///
/// A generation a RESTORE drives is the exception to the whole description: the
/// archive's item set is already the truth for that layer, so nothing is
/// assigned or published. The regenerated objects are reconciled against the
/// restored ids instead (<see cref="ReconcileRestoredItems"/>), which is what
/// keeps one physical object from becoming two item families.
/// </summary>
internal sealed class GeneratedItemAuthority(
	ISessionControl session,
	IItemControl items,
	ItemIdAllocator ids,
	GeneratedItemReconcile reconcile,
	LayerSupplySite supplySite,
	ItemKernelAuthority kernel,
	ILogger<GeneratedItemAuthority> log)
{
	private readonly ISessionControl _session = session;
	private readonly IItemControl _items = items;
	private readonly ItemIdAllocator _ids = ids;
	private readonly GeneratedItemReconcile _reconcile = reconcile;
	private readonly ILogger<GeneratedItemAuthority> _log = log;

	private WorldGeneration? _finishedWorld;
	private bool _checkEntrants;

	internal void BindToSession()
	{
		_session.RemoteSceneChanged += OnRemoteSceneChanged;
		_session.HostOpened += OnHostOpened;
		_items.ItemPickedUp += supplySite.PickedUp;
	}

	internal void Unbind()
	{
		_session.RemoteSceneChanged -= OnRemoteSceneChanged;
		_session.HostOpened -= OnHostOpened;
		_items.ItemPickedUp -= supplySite.PickedUp;
		ResetLayer();
	}

	internal void ResetLayer()
	{
		_finishedWorld = null;
		supplySite.Clear();
	}

	private void OnRemoteSceneChanged(ulong peer, bool inWorld) => _checkEntrants |= inWorld;
	private void OnHostOpened() => _checkEntrants = true;

	// FinishWorldGeneration resumes after the fade. The next Update includes loot created in Start.
	internal void SchedulePublish() => _finishedWorld = WorldGeneration.world;

	internal void Update()
	{
		supplySite.Refresh();
		var world = _finishedWorld;
		_finishedWorld = null;
		if (world != null && world == WorldGeneration.world && HarmonyTraverse.HasLiveWorld)
		{
			Publish();
			_checkEntrants = true;
		}

		if (_checkEntrants && HarmonyTraverse.HasLiveWorld && !HarmonyTraverse.IsGenerating() && !_items.RestoredWorldItemsPending)
		{
			_checkEntrants = false;
			if (_session.Role != SessionRole.Guest && kernel.Gifts.Site is { } site && IsStartingLayer())
			{
				EnsureGift(_session.LocalSteamId, site);
				foreach (var peer in _session.InWorldRemoteSteamIds())
				{
					EnsureGift(peer, site);
				}
			}
		}
	}

	private static bool IsStartingLayer() => WorldGeneration.world.biomeDepth == 0
		&& WorldGeneration.world.biomeOverride == WorldGeneration.OverrideSceneType.None;

	private void EnsureGift(ulong peer, (float X, float Y) site)
	{
		if (kernel.Gifts.Owner(peer) is not { } owner)
		{
			_log.LogWarning("No verified character owner for a starting gift.");
			return;
		}

		if (kernel.Gifts.TryFind(owner, out var previous))
		{
			// A collected box is ordinary loot. A change of transport can change the
			// viewer number for a box still on the ground, never its saved owner.
			if (previous != 0 && ItemInstanceId.TryFindItem(previous, out var existing)
				&& existing.TryGetComponent<StartingGift>(out var gift) && gift.Peer != peer)
			{
				StartingGift.Bind(existing, peer, _session.LocalSteamId);
				kernel.TryUpdateState(_session.LocalSteamId, previous, ItemStateCodec.CaptureItem(existing, -1), out _, out _);
			}
			return;
		}

		var copy = Utils.Create("present", new Vector2(site.X, site.Y), 0f).GetComponent<Item>();
		var entry = BuildEntry(copy, -1, owner, peer);
		_items.SendItemSpawned(entry.ItemId, entry.Item, entry.Pos, entry.Vel, entry.Rotation, false, 0f);
	}

	private void Publish()
	{
		if (_session.Role == SessionRole.Guest)
		{
			return; // guests never enumerate — the host's snapshot is authoritative
		}

		if (_items.RestoredWorldItemsPending)
		{
			ReconcileRestoredItems();
			return;
		}

		var entries = new List<WorldItem>();

		// Ground items: every standalone world item without an id is a
		// generation-time item (runtime drops/throws got ids the moment they
		// entered the domain). Container contents ride inside their parent's
		// Contents — never enumerated independently. The starting supplies are
		// NOT enumerated anymore: every side self-assigns its own ids (the id
		// space is per-SteamId, ItemIdAllocator) and the guests report their
		// carried inventory to the host's transfer table (CarriedInventoryReporter)
		// — the old host-distributed carried ids gave every side the SAME ids
		// for different objects (a drop collided with another side's backpack
		// copy).
		foreach (var item in Item.allItems)
		{
			if (item.GetComponent<ItemInstanceId>() != null) // Unity object — ==; already in the domain
			{
				continue;
			}

			// A clone display proxy is presentation, not a world item: the clone renderer owns its
			// lifetime and detaches a stale one (Container.UnloadItem) before its deferred destroy, so
			// publishing it would hand an id to an object Unity is about to delete — the id then comes
			// back as a destroy report and lands in the kernel's terminal set (batch `20261006-h`).
			if (ItemWorldSync.IsDisplayProxy(item))
			{
				continue;
			}

			if (!ItemWorldSync.IsStandaloneWorldItem(item))
			{
				continue;
			}

			// Only the native, still unnamed present from the holiday generation
			// pass establishes a site. Runtime drops and the restored cut bypass it.
			if (item.id == "present" && kernel.Gifts.Site is null && IsStartingLayer()
				&& kernel.QueryRun()?.Seed.Season == (byte)SeasonalManager.SeasonalEventType.Holidays)
			{
				var point = item.transform.position;
				kernel.Gifts.Start(point.x, point.y);
				if (kernel.Gifts.Owner(_session.LocalSteamId) is { } owner)
				{
					entries.Add(BuildEntry(item, -1, owner, _session.LocalSteamId));
					continue;
				}
			}

			entries.Add(BuildEntry(item, slotIndex: -1));
		}

		// These copies have not had their first Start yet. Allocate and
		// publish them now, before the ordinary runtime item hook runs.
		foreach (var extra in LayerSupplySite.ExtraCopies(_session))
		{
			entries.Add(BuildEntry(extra, slotIndex: -1));
		}

		supplySite.FinishReconciliation();
		_items.PublishGeneratedItems(entries);
		_log.LogInformation("[GenItems] host published {Ground} ground items.", entries.Count);
	}

	/// <summary>
	/// A mid-run restore owns this layer's item set: the objects the game just
	/// regenerated are the SAME physical objects the cut described, so they are
	/// reconciled against the restored ids — bind a matching object, materialize
	/// what generation did not create, destroy the leftovers the cut never
	/// described — instead of being published under fresh ids. It runs at the
	/// publish moment (one frame after the generation-finished edge), NOT at the
	/// baseline capture: corpse loot spawns in CorpseScript.Start a frame after the
	/// edge, and reconciling earlier would leave those objects behind as duplicates.
	/// </summary>
	private void ReconcileRestoredItems()
	{
		var restored = _items.ReadRestoredWorldItems();
		var outcome = _reconcile.Apply(restored, restoringCut: true);
		_items.CompleteRestoredWorldItems(outcome.Applied, outcome.Refused);
		_log.LogInformation(
			"[GenItems] restored cut: {Applied} of {Entries} restored item(s) landed ({Bound} bound, {Materialized} materialized), {Destroyed} regenerated leftover(s) destroyed.",
			outcome.Applied, outcome.Entries, outcome.Bound, outcome.Materialized, outcome.Destroyed);
	}

	/// <summary>Allocate the host's id (the host's counter — ids can never collide with a guest's) and capture the full state.</summary>
	private WorldItem BuildEntry(Item item, int slotIndex, string? owner = null, ulong peer = 0)
	{
		var itemId = _ids.Allocate(item);
		if (owner is not null && kernel.Gifts.Reserve(owner, itemId))
		{
			StartingGift.Bind(item, peer, _session.LocalSteamId);
		}
		supplySite.Observe(itemId, item);
		NameContainerContents(item);
		var pos = item.transform.position;
		var vel = item.rb.velocity;
		return new WorldItem(
			itemId,
			ItemStateCodec.CaptureItem(item, slotIndex),
			new NetVector2(pos.x, pos.y),
			new NetVector2(vel.x, vel.y),
			0,
			item.transform.eulerAngles.z,
			false);
	}

	/// <summary>
	/// A generated CONTAINER's contents are items of this world and must be nameable like any other: the
	/// local capture carries them inside the parent's <c>Contents</c>. The kernel publishes one contained
	/// row per child alongside the ground census, so an id-less child is an item no report can
	/// address — a give from inside a generated container would name nothing and be refused by the give
	/// bound. Stamped here, at the one place a generation-time item is published; the guests bind or
	/// materialize the same ids from the snapshot (<c>ItemStateCodec.RestoreContent</c> attaches a non-zero
	/// id), and the host's own rows are written by <c>ItemService.PublishGeneratedItems</c>.
	/// </summary>
	private void NameContainerContents(Item item)
	{
		var container = item.GetComponent<Container>();
		if (container == null) // Unity object — ==
		{
			return;
		}

		for (var i = 0; i < container.transform.childCount; i++)
		{
			var child = container.transform.GetChild(i).GetComponent<Item>();
			if (child == null || ItemWorldSync.IsDisplayProxy(child)) // Unity objects — ==
			{
				continue;
			}

			_ids.Allocate(child);
			NameContainerContents(child);
		}
	}
}
