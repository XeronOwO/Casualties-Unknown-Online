using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.Tutorial;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// World-item reconciliation: the authoritative snapshot (periodic keyframe /
/// world entry) aligned against the local scene — kill the stale, materialize
/// the missing, re-align drifted condition. Split out of ItemApplication
/// (gate-driven — the application class kept growing with every remote
/// message shape). The materialization primitives live in
/// <see cref="ItemApplication"/>; this class owns the reconcile-only logic.
/// </summary>
internal sealed class ItemReconcile(
	ISessionControl session,
	IItemControl items,
	ItemApplication itemApplication,
	StandingItemMaterializer standing,
	DropProtectionGuard guard,
	LayerSupplySite supplySite,
	ILogger<ItemReconcile> log)
{
	private readonly IItemControl _items = items;
	private readonly ItemApplication _app = itemApplication;
	private readonly StandingItemMaterializer _standing = standing;
	private readonly DropProtectionGuard _guard = guard;
	private readonly ILogger<ItemReconcile> _log = log;

	/// <summary>The frame the late-local sweep last ran in: UnityEngine.Object.Destroy lands at end of frame, so two applies inside one frame would otherwise see — and count — the same objects twice (batch 20261002-j's review, minor-2).</summary>
	private int _straySweepFrame = -1;

	internal void BindToSession() => _items.ItemSnapshotReceived += OnRemoteItemSnapshot;

	internal void Unbind() => _items.ItemSnapshotReceived -= OnRemoteItemSnapshot;

	/// <summary>
	/// The authoritative world-item snapshot arrived (world entry): reconcile —
	/// destroy local world items missing from the snapshot, materialize the
	/// snapshot's items (world first, then container contents — the parent
	/// objects must exist).
	/// Runs inside a RemoteApply scope like every remote application — the
	/// parity is neutral by design (KillRemoteItem zeroes ids and SpawnWorldItem
	/// attaches them before Item.Start runs, so the local-report hooks observe
	/// the same things with or without the scope), and it makes "every remote
	/// mutation carries its call identity" an invariant rather than a habit.
	/// A snapshot is applied only while this side has a LIVE world: in the menu
	/// (or mid-generation) the rows would materialize the table into a scene that
	/// cannot host it — the next keyframe re-delivers once the world is live
	/// (batch 20261002-h).
	/// </summary>
	private void OnRemoteItemSnapshot(IReadOnlyList<WorldItem> items)
	{
		if (!HarmonyTraverse.HasLiveWorld)
		{
			_log.LogDebug("[Reconcile] {Count} snapshot row(s) ignored: no live world on this side.", items.Count);
			return;
		}

		using (CallContext.Enter(CallContext.Origin.RemoteApply))
		{
			var killed = 0;
			var spawned = 0;
			var notTaken = 0;
			var stray = 0;
			var snapshot = items.ToDictionary(w => w.ItemId);

			foreach (var item in Item.allItems.ToList()) // copy: destroying while iterating
			{
				var idComp = item.GetComponent<ItemInstanceId>();
				// STANDALONE, not just world: a container's contents (a bag's
				// carried items) have an id but NO independent table entry — the
				// entry travels INSIDE the container's Contents. With IsWorldItem
				// here the keyframe killed them as stale ("put an item in the
				// legpouch, dropped it — the host sees it inside, the guest's
				// copy is empty"), which also later fed the "equip the empty
				// pouch → the item is swallowed" chain (the host's container
				// copy with the real contents gets deleted by the pickup).
				// Inventory items are character data (IsStandaloneWorldItem is
				// false on the Body chain).
				if (idComp == null || !ItemWorldSync.IsStandaloneWorldItem(item)) // Unity object — ==
				{
					continue;
				}

				if (!snapshot.ContainsKey(idComp.Id))
				{
					// Snapshot-race guard: a fresh local drop registered AFTER the
					// keyframe was generated is not in it yet — killing it would
					// loop (destroy → ItemDestroy report → the host deletes the
					// table entry → the next keyframe misses it → reconcile kills
					// it again, forever).
					if (_guard.IsProtected(idComp.Id))
					{
						continue;
					}

					// ONE line per kill, naming the id and the scene shape it was killed in: a kill is rare, and the id is what the
					// operator's report ("the item was swallowed after the rearrange") is about — the summary line alone could not say WHICH item died or what it looked
					// like (parent chain, standing marker) when it did.
					_log.LogInformation("[Reconcile] killing {ItemId} ({ItemIdName}) — absent from the {Rows} row snapshot; parent {Parent}, standing {Standing}.",
						idComp.Id,
						item.name,
						snapshot.Count,
						item.transform.parent == null ? "<none>" : item.transform.parent.name,
						StandingItems.Is(item) ? "yes" : "no");
					_app.KillRemoteItem(item);
					_guard.Remove(idComp.Id);
					killed++;
				}
			}

			// Late locals: this side's own generation can land objects AFTER the table was
			// applied (batch 20261002-j's 5 fps stress run left 7 id-less world items beside
			// their materialized rows). An id-less standalone world item on a live, finished
			// world is either one of those late locals (its row was already materialized, or
			// will be re-delivered) or a local object the authority's table does not know —
			// the same rule GeneratedItemReconcile.Apply runs at apply time, here on the
			// keyframe's cadence so convergence cannot strand late arrivals. Tutorial props
			// stay: they are deliberately id-less until picked up
			// (ItemWorldSync.OnItemInstantiated). A DISPLAY PROXY is neither shape: the clone
			// renderer owns its lifetime and its own retire step is what detaches one into the
			// world (Container.UnloadItem), so killing it here would reach into the presentation
			// domain — the same confusion that let batch `20261006-h`'s adopt scan claim a
			// retired proxy. The batch-20261002-j staging runs showed the
			// adopt-first landing cannot reach the seven objects observed (they sat farther from
			// the authority row than the adopt tolerance), so the sweep is what converges the
			// observed case.
			if (_straySweepFrame != Time.frameCount)
			{
				_straySweepFrame = Time.frameCount;
				foreach (var item in Item.allItems.ToList())
				{
					if (item.GetComponent<ItemInstanceId>() != null) // Unity object — ==
					{
						continue;
					}

					if (!ItemWorldSync.IsStandaloneWorldItem(item)
						|| item.GetComponent<TutorialClawProp>() != null // Unity object — ==
						|| ItemWorldSync.IsDisplayProxy(item))
					{
						continue;
					}

					_app.KillRemoteItem(item);
					_log.LogInformation("[Reconcile] dropped late id-less {Type} at ({X:F1},{Y:F1}) — the authority's table holds no row for it.",
						item.id, item.transform.position.x, item.transform.position.y);
					stray++;
				}
			}

			// State alignment: decay (Item.HandleDecay) runs per side on
			// Time.deltaTime — with the generation-time guard the sides start
			// decaying together, but edge conditions (an item wet on one side at
			// a liquid-block boundary, a Geiger counter toggled on one side) can
			// still drift the rate. The keyframe re-aligns the condition (the
			// host refreshed the table's condition right before sending).
			// Battery charge decays INTO the condition (BatteryItem.DrainCharge,
			// BatteryItem.cs:136) — a placed device's power drain is covered by
			// this same alignment. POSITION stays owned by the position stream —
			// never placed here.
			// The same keyframe now also re-aligns the top-level item state that
			// is not covered by a dedicated event: favourited, liquid stacks and
			// [Saveable] component states (flashlight mode, gun state, custom
			// behaviours). Before this, component/liquid state of an existing
			// world item only advanced at its last report/correction time, so a
			// dropped event was not self-healed. Contents are intentionally left
			// to the content/container message family — this is the periodic
			// top-level self-heal, not a full recursive reconcile. A separately
			// named child may change condition while it stays in its container.
			var aligned = 0;
			foreach (var row in items)
			{
				if (row.ParentItemId != 0 && ItemInstanceId.TryFindItem(row.ItemId, out var child)
					&& ItemWorldSync.AtWorldLocation(child, row.Item.ItemId, row.ParentItemId)
					&& row.Item.Condition is >= 0f and <= 1f && Mathf.Abs(child.condition - row.Item.Condition) > 0.0005f)
				{
					child.condition = row.Item.Condition;
					aligned++;
				}
			}
			foreach (var item in Item.allItems)
			{
				var idComp = item.GetComponent<ItemInstanceId>();
				if (idComp == null || !ItemWorldSync.IsStandaloneWorldItem(item)) // Unity object — ==
				{
					continue;
				}

				if (!snapshot.TryGetValue(idComp.Id, out var w))
				{
					continue;
				}

				// CaptureDigest is the cheap top-level surface (no recursive
				// contents); TopLevelMatches ignores the content ids.
				if (!ItemStateEquality.TopLevelMatches(ItemStateCodec.CaptureDigest(item), w.Item, 0.0005f))
				{
					item.condition = w.Item.Condition;
					item.favourited = w.Item.Favourited;
					item.label = w.Item.Label ?? "";
					item.colorSwatch = w.Item.ColorSwatch;
					ItemStateCodec.RestoreLiquids(item, w.Item.Liquids);
					ItemStateCodec.RestoreComponentStates(item, w.Item.Components);
					aligned++;
				}
			}

			if (aligned > 0)
			{
				_log.LogInformation("[Reconcile] aligned condition of {Aligned} items.", aligned);
			}

			// POSITION is aligned continuously by the adaptive position stream (every
			// item, sleeping included) — the reconcile does NOT place anything:
			// a 5 s direct placement after the stream already lerped the copy there
			// would be a jump, and if the copy drifted again it would be yanked
			// back every keyframe ("bounces back every few seconds"). Only the
			// missing ones are materialized here (the snapshot-race window).
			foreach (var w in items.Where(w => w.ParentItemId == 0))
			{
				Land(w, ref spawned, ref notTaken);
			}

			foreach (var w in items.Where(w => w.ParentItemId != 0))
			{
				Land(w, ref spawned, ref notTaken);
			}

			supplySite.FinishReconciliation();
			if (killed > 0 || spawned > 0 || stray > 0 || notTaken > 0)
			{
				_log.LogInformation("[Reconcile] {Count} items: killed {Killed}, spawned {Spawned}, not taken {NotTaken}, dropped {Stray} late id-less world item(s).",
					items.Count, killed, spawned, notTaken, stray);
			}
		}
	}

	/// <summary>
	/// Hand one missing row to the landing seam and count what actually happened: an id present
	/// afterwards is landed (adopted or materialized); one still missing was refused — no live
	/// world on this side, or a prefab the local scene cannot serve — and must not be reported as
	/// a spawn (batch 20261002-j's review, major-4: the count used to be taken from the call, not
	/// from the result).
	/// <para>
	/// A STANDING object is not "already landed": it is this side's incarnation of a CARRIED row whose data
	/// has since moved the id into the world, so it is retired first and the row materializes a proper world
	/// copy here. The question is the MARKER, not the category — the category has already ended for that
	/// object (that is what moved it here), and retiring by the category would leave the object standing
	/// with the recipe's switches on while the position stream drives it.
	/// </para>
	/// </summary>
	private void Land(WorldItem w, ref int spawned, ref int notTaken)
	{
		if (_standing.Retire(w.ItemId, "the data moved the row into the world"))
		{
			_log.LogInformation("[Reconcile] {Type} (id {ItemId}) was standing as a carried row — retired for its world row.", w.Item.ItemId, w.ItemId);
		}
		else
		{
			var existing = ItemApplication.FindWorldItem(w.ItemId);
			if (existing != null) // Unity object — ==
			{
				// Join can deliver individual spawns just before the first snapshot.
				StartingGift.Apply(existing, w.Item, session.LocalSteamId);
				supplySite.Observe(w.ItemId, existing);
				return;
			}
		}

		_app.SpawnWorldItem(w);
		var landed = ItemApplication.FindWorldItem(w.ItemId);
		if (landed == null) // Unity object — ==
		{
			notTaken++;
			return;
		}

		supplySite.Observe(w.ItemId, landed);
		spawned++;
	}
}
