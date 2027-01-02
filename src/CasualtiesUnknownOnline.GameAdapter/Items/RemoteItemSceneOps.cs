using System.Collections;
using System.Collections.Generic;
using CasualtiesUnknownOnline.GameAdapter.Character;
using CasualtiesUnknownOnline.GameAdapter.Tutorial;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Logger = Microsoft.Extensions.Logging.ILogger;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Remote world-item scene operations: materialize, bind, kill and look up
/// remote world-item copies. Split out of <see cref="ItemApplication"/> when
/// the remote-application coordinator reached the architecture line gate; the
/// operations own the same-frame materialization guard and the scene scan
/// primitives while <see cref="ItemApplication"/> keeps the message-handler
/// routing.
/// </summary>
internal sealed class RemoteItemSceneOps(ISessionControl session, StandingItemMaterializer standing, IItemControl items, Logger log)
{
	private readonly ISessionControl _session = session;
	private readonly StandingItemMaterializer _standing = standing;
	private readonly IItemControl _items = items;
	private readonly Logger _log = log;

	/// <summary>How close a generation-time object must sit to an authority row's reported position to count as that row's copy.</summary>
	internal const float AdoptTolerance = 1.5f;

	/// <summary>Remove an item object as a REMOTE application: zero its instance id(s)
	/// immediately, then Destroy. UnityEngine.Object.Destroy is deferred to
	/// end-of-frame, so the OnDestroy hook fires AFTER the reentry guard has
	/// been restored — without zeroing the ids first, every remote deletion
	/// would echo back as a local destroy report and kill the peer's own copy
	/// (observed: picking up an item destroyed it on the picker's side too).
	/// The whole SUBTREE is zeroed, contents included: a destroyed container
	/// takes its contents with it (Unity destroys children with the parent),
	/// and a child's id still set would report ITS destruction the same way —
	/// the picker's just-picked-up content vanished right after the pickup
	/// (the deferred destroy of a remote-killed bag re-reported each carried
	/// item as locally destroyed; the peer then deleted the content it had
	/// just received).</summary>
	internal void KillRemoteItem(Item item)
	{
		// A drop can return this id before the coroutine resumes. Retire the entire
		// copy now, keeping its zeroed markers so Start cannot report a new spawn.
		ItemInstanceId.ZeroSubtree(item);
		var marker = item.GetComponent<ItemInstanceId>();
		if (marker != null && marker.RemoteSpawnFrame == Time.frameCount)
		{
			// FreshItemDrop.OnDestroy needs the outline created in Start.
			item.StartCoroutine(KillNextFrame(item));
			return;
		}

		// A second snapshot or spawn can land before Unity runs OnDestroy. The
		// unnamed generation copy must already be ineligible for adoption.
		item.gameObject.SetActive(false);
		Object.Destroy(item.gameObject);
	}

	private static IEnumerator KillNextFrame(Item item)
	{
		yield return null;
		if (item != null) // Unity object — ==
		{
			Object.Destroy(item.gameObject);
		}
	}

	/// <summary>Find an item by its instance id. Item.allItems registers in Item.Start
	/// (Item.cs:118) — ONE frame after Instantiate — so a message arriving in
	/// the same frame as a materialization misses the table (observed: a pickup
	/// relay 3 ms after the drop left the world phantom forever — "moving an
	/// item makes a duplicate drop on the peer"). Fall back to a scene scan
	/// (slow, but only on the miss path) to cover the not-yet-registered window.</summary>
	internal static Item? FindWorldItem(ulong itemId)
	{
		// O(1) fast path: the ItemInstanceId index is maintained when ids are
		// stamped/zeroed/destroyed, so the guest's per-frame item-follow pump
		// no longer scans every item in the scene for every followed id. A proxy
		// that somehow carries an id is refused here too: the test is the shared
		// ItemWorldSync.IsDisplayProxy, which also answers for a proxy the clone
		// renderer has already deactivated (batch `20261006-h`).
		if (ItemInstanceId.TryFindItem(itemId, out var indexed)
			&& !ItemWorldSync.IsDisplayProxy(indexed))
		{
			return indexed;
		}

		// Fallback for any historical/edge path where an id-bearing object was
		// not registered (or the indexed hit was a display proxy). This is not
		// on the steady-state hot path any more.
		foreach (var item in Item.allItems)
		{
			// Remote clone inventory items are display proxies, not domain
			// objects. Even if an id leaks into a proxy, domain application
			// must never address the proxy (a drop/correction would unparent it
			// from the clone and produce a ghost world item).
			if (ItemWorldSync.IsDisplayProxy(item))
			{
				continue;
			}

			var idComp = item.GetComponent<ItemInstanceId>();
			if (idComp != null && idComp.Id == itemId) // Unity object — ==
			{
				return item;
			}
		}

		foreach (var item in Object.FindObjectsOfType<Item>())
		{
			if (ItemWorldSync.IsDisplayProxy(item))
			{
				continue;
			}

			var idComp = item.GetComponent<ItemInstanceId>();
			if (idComp != null && idComp.Id == itemId) // Unity object — ==
			{
				return item;
			}
		}

		return null;
	}

	/// <summary>Find a generation-time (id-less) item of the same definition near Pos —
	/// the materialization bind target. Which candidates may be claimed at all is
	/// <see cref="AdoptTargetRule"/>'s decision (the named tie-break): only a LIVE,
	/// non-proxy, still-unsynced world object counts, so a clone display proxy the
	/// renderer has already retired is refused and the row materializes its own object
	/// instead. An ancestor lookup of the marker is NOT that test — the renderer
	/// deactivates the proxy before its deferred destroy, and an inactive object is
	/// invisible to the default <c>includeInactive: false</c> lookups
	/// (batch `20261006-h`: the retired proxy was adopted, then destroyed with the
	/// stamped id, which left the id <c>terminal</c> in the kernel with no object in
	/// the world).</summary>
	internal static Item? FindExistingAt(NetVector2 pos, string itemId)
	{
		var target = new Vector2(pos.X, pos.Y);
		foreach (var item in Item.allItems)
		{
			// During a restore most rows do not even share a definition. Avoid
			// evaluating six Unity lookups for each unrelated object.
			var sameDefinition = item.id == itemId;
			if (!sameDefinition)
			{
				continue;
			}

			if (!AdoptTargetRule.Allows(
					sameDefinition: sameDefinition,
					alreadySynced: item.GetComponent<ItemInstanceId>() != null, // Unity object — ==; already an item-domain object
					displayProxy: ItemWorldSync.IsDisplayProxy(item),
					retired: !item.gameObject.activeInHierarchy,
					worldItem: ItemWorldSync.IsWorldItem(item),
					tutorialProp: item.GetComponent<TutorialClawProp>() != null, // Unity object — ==
					withinTolerance: Vector2.Distance(item.transform.position, target) <= AdoptTolerance))
			{
				continue;
			}

			return item;
		}

		return null;
	}

	/// <summary>Place an item inside its world container: the container's instance id
	/// (parentItemId) was allocated by the ORIGINATOR (possibly a generation-time
	/// container on first use — trash bags have no id until then), so the local
	/// container may not have it yet — bind it by the carried position, mirroring
	/// the game's LoadItem semantics (position + physics off + visibility).</summary>
	internal void BindToContainer(Item item, ulong parentItemId, NetVector2 parentPos)
	{
		var parent = FindWorldItem(parentItemId);
		if (parent != null && parent.GetComponent<Container>() != null) // Unity objects — ==
		{
			_log.LogInformation("[ItemBind] container {ContainerId} found — loading {Type} into it.", parentItemId, item.id);
			parent.GetComponent<Container>()?.LoadItem(item); // the game's own load semantics (position, physics, visibility)
			return;
		}

		// Generation-time container not bound yet — find it by position and
		// stamp the originator's id onto it (idempotent: already bound to a
		// different id → not ours, keep looking). The position tolerance is
		// generous: the container may have been nudged by physics since the
		// report; a lone unbound container of the same type is accepted as a
		// fallback.
		var candidates = Object.FindObjectsOfType<Container>();
		foreach (var container in candidates)
		{
			var containerItem = container.GetComponent<Item>();
			if (containerItem == null) // Unity object — ==
			{
				continue;
			}

			// A clone display proxy is never the generation-time container this
			// stamp is for: the clone renderer owns that object, and stamping the
			// originator's container id onto one would put a display object into the
			// item domain — the same shape as the adopt path's defect (batch
			// `20261006-h`), one call site over.
			if (ItemWorldSync.IsDisplayProxy(containerItem))
			{
				continue;
			}

			if (Vector2.Distance(container.transform.position, new Vector2(parentPos.X, parentPos.Y)) > 3f)
			{
				continue;
			}

			var idComp = containerItem.GetComponent<ItemInstanceId>();
			if (idComp != null && idComp.Id != parentItemId) // Unity object — ==; bound to a different container
			{
				continue;
			}

			if (idComp == null) // Unity object — ==
			{
				idComp = containerItem.gameObject.AddComponent<ItemInstanceId>();
				idComp.Id = parentItemId;
			}

			_log.LogInformation("[ItemBind] container {ContainerId} bound by position ({X:F1},{Y:F1}) — loading {Type} into it.",
				parentItemId, parentPos.X, parentPos.Y, item.id);
			container.LoadItem(item);
			return;
		}

		// Fallback: a lone unbound container of the same definition anywhere —
		// the position report may be stale (the container moved after the
		// report was sent).
		foreach (var container in candidates)
		{
			var containerItem = container.GetComponent<Item>();
			if (containerItem == null || containerItem.id != item.id) // Unity object — ==
			{
				continue;
			}

			if (containerItem.GetComponent<ItemInstanceId>() != null // Unity object — ==; already bound
				|| ItemWorldSync.IsDisplayProxy(containerItem))
			{
				continue;
			}

			containerItem.gameObject.AddComponent<ItemInstanceId>().Id = parentItemId;
			_log.LogInformation("[ItemBind] container {ContainerId} bound as the lone {Type} (stale position {X:F1},{Y:F1}).",
				parentItemId, item.id, parentPos.X, parentPos.Y);
			container.LoadItem(item);
			return;
		}

		_log.LogWarning("[ItemBind] container {ParentItemId} for {Type} not found at ({X:F1}, {Y:F1}) — item stays where it is.",
			parentItemId, item.id, parentPos.X, parentPos.Y);
	}

	/// <summary>Recursive authoritative-state apply: the top-level fields, then per-content
	/// (recurse into an existing one, materialize a missing one with its id).</summary>
	internal static void ApplyAuthoritativeState(Item target, CharacterItemMsg authoritative)
	{
		target.condition = authoritative.Condition;
		target.favourited = authoritative.Favourited;
		target.label = authoritative.Label ?? "";
		target.colorSwatch = authoritative.ColorSwatch;
		ItemStateCodec.RestoreLiquids(target, authoritative.Liquids);
		ItemStateCodec.RestoreComponentStates(target, authoritative.Components);
		RemoteItemPresentation.ApplyDynamiteFuse(target, authoritative);

		var container = target.GetComponent<Container>();
		if (container == null || authoritative.Contents.Count == 0) // Unity object — ==
		{
			return;
		}

		var children = new Dictionary<ulong, Item>();
		for (var i = 0; i < container.transform.childCount; i++)
		{
			var child = container.transform.GetChild(i).GetComponent<Item>();
			var idComp = child != null ? child.GetComponent<ItemInstanceId>() : null; // Unity objects — ==
			if (idComp != null && idComp.Id != 0)
			{
				children[idComp.Id] = child!; // idComp non-null ⇒ child non-null
			}
		}

		foreach (var childData in authoritative.Contents)
		{
			if (childData.InstanceId != 0 && children.TryGetValue(childData.InstanceId, out var child))
			{
				ApplyAuthoritativeState(child!, childData); // found ⇒ non-null
			}
			else
			{
				ItemStateCodec.RestoreContentDropping(target, container, childData);
			}
		}
	}

	/// <summary>
	/// Materialize a world item from its carried state: instantiate the
	/// definition prefab, restore condition/components/liquids/contents, attach
	/// the instance id and place it (into its container when the parent exists).
	/// The Item.Start hook sees the already-attached id and does not re-report.
	/// </summary>
	internal void SpawnWorldItem(WorldItem w)
	{
		// This is the ONE entry every world materialization goes through (the spawn event, the drop, the
		// cook replay, the reconcile's landing, the restored-cut reconcile), so it is where a standing
		// incarnation of the row is retired first: the data has just declared the id a WORLD item, and
		// leaving the carried copy in place would make the idempotency guard below read it as "already
		// present" — no world copy would ever be materialized, and the invisible, unsimulated object would
		// then be driven as a world item until some later keyframe retired it. Retiring here covers every
		// caller, including the ones that branch before reaching this method.
		_standing.Retire(w.ItemId, "the data moved the row into the world");

		// A remote world item is a world fact: materializing one without a world
		// scene is exactly the menu-scene burst of batch 20261002-h (each copy's
		// Item.Update dereferences WorldGeneration.world every frame). The host
		// also keeps its copy while its own generation runs — there it is the only
		// side that will ever create the item — while the guest refuses that race
		// (the periodic keyframe re-delivers once the world is live).
		if (!HarmonyTraverse.HasWorld)
		{
			_log.LogDebug("[ItemSpawn] ignored {Type} (id {ItemId}): no world scene on this side.", w.Item.ItemId, w.ItemId);
			return;
		}

		if (_session.Role == SessionRole.Guest && HarmonyTraverse.IsGenerating())
		{
			_log.LogDebug("[ItemSpawn] ignored {Type} (id {ItemId}): this side's world is still generating.", w.Item.ItemId, w.ItemId);
			return;
		}

		// Idempotency: if a scene object with this instance id already exists,
		// never materialize a second copy. The most common case is the
		// originator's own local item: the guest reports an ItemSpawn command,
		// the host commits and broadcasts the batch back to every guest
		// (originator included), and without this guard ItemApplication would
		// instantiate a duplicate beside the local original. Duplicate ids are
		// also how "one copy syncs with the host, two extra copies are
		// unsynced/frozen" appears — the position stream can only drive one
		// object, so the extras stay kinematic/twitching forever.
		if (WorldItemLandingLookup.Contains(w.ItemId))
		{
			_log.LogDebug("[ItemSpawn] {Type} (id {ItemId}) already present locally — skipping duplicate materialization.",
				w.Item.ItemId, w.ItemId);
			return;
		}

		// A generation-time object may already exist at this spot (world-gen
		// determinism puts the same objects on every side): bind the instance
		// id to it instead of materializing a duplicate — a second copy would
		// also be killed by the next snapshot reconcile (one table entry, two
		// scene objects) and a generation-time container that was already
		// bound must NOT be re-materialized either ("items overlapping").
		var existing = FindExistingAt(w.Pos, w.Item.ItemId);
		if (existing != null && BindExistingItem(existing, w)) // Unity object — ==
		{
			return;
		}

		MaterializeWorldItem(w);
	}

	/// <summary>Materialize the authority row as a fresh object — the ordinary landing for a row with no local generation-time object to adopt.</summary>
	private void MaterializeWorldItem(WorldItem w)
	{
		_log.LogInformation("[ItemSpawn] materializing {Type} (id {ItemId}) at ({X:F1},{Y:F1}), vel ({VX:F1},{VY:F1}), container {ContainerId}.",
			w.Item.ItemId, w.ItemId, w.Pos.X, w.Pos.Y, w.Vel.X, w.Vel.Y, w.ParentItemId);
		var prefab = ItemPrefabResolver.Load(w.Item.ItemId);
		if (prefab == null) // Unity object — ==
		{
			_log.LogWarning("Cannot materialize item {ItemId}: definition '{Type}' not found.", w.ItemId, w.Item.ItemId);
			return;
		}

		var obj = Object.Instantiate(prefab, new Vector3(w.Pos.X, w.Pos.Y, 0f), Quaternion.Euler(0f, 0f, w.Rotation)) as GameObject;
		if (obj == null) // Unity object — ==
		{
			_log.LogWarning("Cannot materialize item {ItemId}: instantiate returned null.", w.ItemId);
			return;
		}

		obj.SetActive(true); // the cached custom template is inactive; every item instance must be live
		var item = obj.GetComponent<Item>(); // the definition prefab carries Item — Instantiate succeeded, so it exists
		item.condition = w.Item.Condition; // direct write, like the save restore (SaveSystem.cs:306) — SetCondition would drain water by ratio
		item.favourited = w.Item.Favourited;
		item.label = w.Item.Label ?? "";
		item.colorSwatch = w.Item.ColorSwatch;
		var marker = item.gameObject.AddComponent<ItemInstanceId>();
		marker.Id = w.ItemId;
		marker.RemoteSpawnFrame = Time.frameCount;
		ItemStateCodec.RestoreLiquids(item, w.Item.Liquids);
		ItemStateCodec.RestoreComponentStates(item, w.Item.Components);
		StartingGift.Apply(item, w.Item, _session.LocalSteamId);
		ItemStateCodec.RestoreContents(item, w.Item.Contents);
		MaterializeRowContents(item, w);
		if (w.FreshItemDrop)
		{
			item.gameObject.AddComponent<FreshItemDrop>(); // the glowing floating pickup effect (self-destroys when the setting is off)
		}

		if (w.ParentItemId != 0)
		{
			BindToContainer(item, w.ParentItemId, w.ParentPosition);
		}

		ApplyWorldMotion(item.rb, w.Vel, w.AngularVelocity);
		if (_session.Role == SessionRole.Guest && item.rb.bodyType != RigidbodyType2D.Static)
		{
			// The guest's world items are frozen (kinematic) from birth — a
			// dynamic materialization would simulate locally until the position
			// stream takes over: the same non-authoritative window as a local
			// roll-out (see ItemWorldSync.OnItemDropped), then a yank-back when
			// the stream arrives. Frozen at the reported spot = the host's
			// simulation start, same phase; ItemPositionFollow switches it to
			// local physics on the first stream tick.
			item.rb.bodyType = RigidbodyType2D.Kinematic;
		}
	}

	internal void ApplyWorldMotion(Rigidbody2D body, NetVector2 velocity, float spin)
	{
		if (body.bodyType == RigidbodyType2D.Static)
		{
			return;
		}

		body.velocity = new Vector2(velocity.X, velocity.Y);
		body.angularVelocity = spin;
		// Body.ThrowItem protects a moving item against tunnelling. Continue
		// restores whole piles with zero momentum. Keep their authored modes
		// so waking the pile does not run continuous checks on every pair.
		if (_session.Role == SessionRole.Host && (velocity.X != 0f || velocity.Y != 0f || spin != 0f))
		{
			body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
		}
	}

	/// <summary>
	/// Materialize the container's contents FROM THE AUTHORITY'S ROWS, which is the only list that has them.
	///
	/// <para>
	/// The kernel keeps every contained item as a row of its own — <c>ItemData</c> carries no children "so the container graph is authoritative and
	/// acyclic" — so the message that reports a container holds only the container's own state. A receiver that materialized a world container from that
	/// message therefore built an EMPTY one while the children's rows still said they were inside it (a dropped toolbox arrived empty on the other side,
	/// 2026-10-26, and the custody projection reported `RowWithoutObject:Contained` every second). Asking the rows is the fix at the boundary stage 2 of
	/// the custody work names: a view is built from the rows, never from the payload.
	/// </para>
	///
	/// <para>
	/// Each child goes through <see cref="SpawnWorldItem"/> with this item as its parent, so the ordinary landing rules apply to it too: a nested
	/// container's own children recurse, an object already present is not duplicated, and the game's own <c>Container.LoadItem</c> attaches it.
	/// </para>
	/// </summary>
	private void MaterializeRowContents(Item containerItem, WorldItem w)
	{
		if (containerItem.GetComponent<Container>() == null) // Unity object — ==
		{
			return;
		}

		var rows = _items.QueryJudgedItems();
		var children = ItemCustodyComparison.ContainedIn(rows, w.ItemId);
		if (children.Count == 0)
		{
			return;
		}

		_log.LogInformation("[ItemSpawn] {Type} (id {ItemId}) carries {Count} row(s) — materializing its contents from the authority.", w.Item.ItemId, w.ItemId, children.Count);
		using var landing = WorldItemLandingLookup.EnterReconcile();
		foreach (var child in children)
		{
			if (WorldItemLandingLookup.Contains(child.Identity.InstanceId))
			{
				continue;
			}

			SpawnWorldItem(new WorldItem(
				child.Identity.InstanceId,
				ItemKernelCodec.ToCharacterItem(child),
				w.Pos,
				default,
				w.ItemId,
				w.Rotation,
				FreshItemDrop: false,
				w.Pos));
		}
	}

	/// <summary>
	/// Adopt an already-present generation-time object as the authority row's copy: stamp the
	/// instance id, restore the originator's state over it (condition/liquids/components AND
	/// contents), align it to the reported transform and place it into its container. Returns
	/// false when the object carries a DIFFERENT non-zero id — it is not this row's copy and the
	/// row must materialize beside it instead. That guard is defensive: both call sites pass a
	/// <see cref="FindExistingAt"/> result, which already excludes any object carrying the
	/// component, so the false branch is unreachable today (batch 20261002-j's review, minor-1).
	/// </summary>
	private bool BindExistingItem(Item existing, WorldItem w)
	{
		// A loose item dropped near the site cannot inherit the regenerated
		// site's lock, even when it is the first matching row to arrive.
		if (WorldGeneration.world != null && LayerSupplies.CanStack(WorldGeneration.world.biomeDepth, existing.id)
			&& existing.GetComponent<ItemLock>() != null && !w.Item.Components.Exists(c => c.TypeName == nameof(ItemLock)))
		{
			return false;
		}

		var existingId = existing.GetComponent<ItemInstanceId>();
		if (existingId != null && existingId.Id != w.ItemId) // Unity object — ==; bound to a different id
		{
			return false;
		}

		if (existingId == null) // Unity object — ==
		{
			existingId = existing.gameObject.AddComponent<ItemInstanceId>();
			existingId.Id = w.ItemId;
			// Restore = exact rebuild (the bind target is the peer's
			// generation-time object, but its state must become the
			// originator's): condition/liquids/components AND contents.
			// The contents were previously never restored here — a
			// generation-time container that the originator loaded items
			// into and dropped came out EMPTY on the peer ("host put a
			// water bottle in the trash bag, dropped it — the guest
			// picked up an empty bag"). ApplyAuthoritativeState matches
			// contents by id so the container's own generation-time
			// contents are not duplicated.
			ApplyAuthoritativeState(existing, w.Item);
			StartingGift.Apply(existing, w.Item, _session.LocalSteamId);
			if (w.FreshItemDrop)
			{
				existing.gameObject.AddComponent<FreshItemDrop>();
			}

			// Align the bound object to the reported state — the
			// generation-time object sits where the world-gen put it,
			// which may differ from the originator's current spot
			// ("item in the wrong place / overlapping" class of bugs).
			existing.transform.position = new Vector3(w.Pos.X, w.Pos.Y, 0f);
			existing.transform.eulerAngles = new Vector3(0f, 0f, w.Rotation);
			ApplyWorldMotion(existing.rb, w.Vel, w.AngularVelocity);
			MaterializeRowContents(existing, w);

			_log.LogInformation("[ItemBind] bound existing {Type} at ({X:F1}, {Y:F1}) to id {ItemId} (no materialization).",
				w.Item.ItemId, w.Pos.X, w.Pos.Y, w.ItemId);
		}

		if (w.ParentItemId != 0)
		{
			BindToContainer(existing, w.ParentItemId, w.ParentPosition);
		}

		return true;
	}

}
