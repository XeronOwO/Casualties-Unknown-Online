using System;
using System.Collections.Generic;
using CasualtiesUnknownOnline.Protocol.Wire;
using CasualtiesUnknownOnline.Runtime.Session;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Items;

/// <summary>
/// Guest-side world-item follow with LOCAL PHYSICS: the host's physics is the
/// authority (adaptive stream of position/velocity/rotation/angular velocity), the
/// guest copies simulate locally (dynamic bodies, ground-layer collisions only)
/// and the stream soft-corrects them (velocity sync every tick, hard snap past
/// a distance threshold). Items start FROZEN (kinematic — the drop-freeze in
/// ItemWorldSync / the materialize in ItemApplication) and switch to local
/// physics on their first stream tick: same-phase start, then continuous
/// simulation (the "smooth but unreal" kinematic render is gone — rotation
/// comes from the local angular velocity, never per-tick hard sets). The
/// non-authoritative interactions (player push, item-item push, trap triggers)
/// are isolated away by the layer matrix: Item (7) collides ONLY with Ground
/// (6); pickup queries (OverlapPoint, PlayerCamera.cs:1423) ignore the matrix,
/// so pickup still works. Host side: no isolation, original game physics.
/// The DECISIONS (settled / ease / snap — <see cref="ItemFollowDecision"/>) are
/// pure; this class is the scene-write shell.
/// </summary>
internal sealed class ItemPositionFollow(IItemControl items, DropProtectionGuard guard, ISessionControl session, ILogger<ItemPositionFollow> log)
{
	/// <summary>Item layer — pickup queries (PlayerCamera.cs:1423/1702/1997) are
	/// queries and ignore the collision matrix, so isolating Item×X never breaks pickup.</summary>
	internal const int ItemLayer = 7;

	/// <summary>Ground layer — the tilemap collider (WorldGeneration.cs:3827-3839).</summary>
	private const int GroundLayer = 6;

	private readonly IItemControl _items = items;
	private readonly DropProtectionGuard _guard = guard;
	private readonly ISessionControl _session = session;
	private readonly ILogger<ItemPositionFollow> _log = log;

	private readonly ItemFollowDecision _follow = new();

	/// <summary>The bounded repetition windows the two per-frame correction lines ask
	/// (<see cref="ItemDistanceLog"/>): a copy whose gap does not close reports its first
	/// lines and then stays quiet, and the lines it would have cost are counted for one
	/// summary when the gap finally closes (or the world goes away). Without it a diverged
	/// world wrote one line per item per frame — batch `20261005-b` grew a 0.8 MB guest log
	/// to 33.4 MB in about four minutes.</summary>
	private readonly ItemDistanceLog _distanceLog = new(suppressAfter: 8);

	/// <summary>The distance each item's divergence line last reported at, so the closing report
	/// (which runs on a frame whose own distance is already near zero) names the band the window
	/// was actually keyed on.</summary>
	private readonly Dictionary<ulong, float> _divergenceAt = [];

	/// <summary>The layer isolation is applied while guest + session active — state-driven edge (idempotent).</summary>
	private bool _isolationApplied;
	private readonly StreamLogWindow<byte> _starts = new();

	internal void BindToSession() => _items.ItemMoveReceived += OnRemoteItemMove;

	internal void Unbind()
	{
		_items.ItemMoveReceived -= OnRemoteItemMove;
		_follow.Clear();
		FlushOutstandingDivergences();
		_starts.Reset();
		_distanceLog.Clear();
		_divergenceAt.Clear();
		RestoreLayerIsolation();
	}

	internal void Update()
	{
		UpdateLayerIsolation();
		if (_follow.Count == 0)
		{
			// Every followed copy left the world (picked up, destroyed, a layer change):
			// the ones still diverged when that happened get their summary here, because
			// their own end-of-divergence report will never come.
			FlushOutstandingDivergences();
			return;
		}

		var deltaTime = Time.deltaTime;
		List<ulong>? removed = null;
		foreach (var key in _follow.Keys) // no per-frame copy; removals are deferred until after the walk
		{
			var item = ItemApplication.FindWorldItem(key);
			// Unity object — ==. Gone (picked up/destroyed), not yet materialized,
			// or no longer a WORLD item (picked into an inventory/hand — the item
			// object persists in Item.allItems, so FindWorldItem still finds it;
			// without this check the stale target keeps yanking the carried item
			// toward the host's last world position — "everything desynced"
			// after picking things up).
			if (item == null || !ItemWorldSync.IsStandaloneWorldItem(item))
			{
				(removed ??= []).Add(key);
				_guard.Remove(key);
				FinishDivergence(key); // picked up or destroyed mid-divergence — its window closes here
				continue;
			}

			var transform = item.transform;
			var position = transform.position;
			var rotation = transform.eulerAngles.z;
			var d = _follow.Decide(key, position.x, position.y, deltaTime, rotation);
			if (d.Mode == FollowMode.Frozen)
			{
				continue; // no target — not yet streamed
			}

			var rb = item.rb;
			if (d.Mode is FollowMode.Settled or FollowMode.Spinning)
			{
				var pose = d.RestPose;
				if (position.x != pose.X || position.y != pose.Y)
				{
					transform.position = new Vector3(pose.X, pose.Y, 0f);
				}
				if (d.Mode == FollowMode.Spinning)
				{
					rb.velocity = Vector2.zero;
					rb.angularVelocity = d.AngVel;
				}
				else
				{
					if (Mathf.Abs(Mathf.DeltaAngle(rotation, pose.Rotation)) > 0.001f)
					{
						transform.eulerAngles = new Vector3(0f, 0f, pose.Rotation);
					}

					// Sleep preserves pickup queries. A non-zero stream velocity wakes the body.
					if (rb.simulated && rb.bodyType == RigidbodyType2D.Dynamic && rb.IsAwake())
					{
						rb.Sleep();
					}
				}

				if (d.LogDivergence)
				{
					ReportDivergence(key, d.Dist);
				}
				else
				{
					FinishDivergence(key);
				}
			}
			else
			{
				// Soft correction while moving: the host's velocity is
				// authoritative — the local physics continues from it every tick.
				// Position within the snap threshold is left to the local
				// simulation (continuous rotation included); past it the copy
				// hard-snaps to the host's state.
				rb.velocity = new Vector2(d.VelX, d.VelY);
				rb.angularVelocity = d.AngVel;
				if (d.HardSnap)
				{
					transform.position = new Vector3(d.TargetX, d.TargetY, 0f);
					transform.eulerAngles = new Vector3(0f, 0f, d.TargetRot);
					ReportSnap(key, d.Dist);
				}
			}
		}

		if (removed is not null)
		{
			foreach (var key in removed)
			{
				_follow.Remove(key);
			}
		}
	}

	/// <summary>
	/// The divergence line, asked through its repetition window: true = write it (a first
	/// line, or a repeat inside the window). A refused line is counted instead, so one
	/// summary carries the whole run of them.
	/// </summary>
	private bool ReportDivergence(ulong itemId, float distance)
	{
		if (!_distanceLog.ShouldLog(ItemDistanceLog.Kind.Settle, itemId, distance, out var repeat))
		{
			_distanceLog.Repeated(ItemDistanceLog.Kind.Settle, itemId, distance);
			return false;
		}

		_divergenceAt[itemId] = distance;
		_log.LogInformation(
			"[ItemPhysics] settle {Id} d={Dist:F2} (repeat {Repeat}{Suppressed}).",
			itemId,
			distance,
			repeat,
			OutstandingSuffix());
		return true;
	}

	/// <summary>The hard-snap line, bounded exactly like the divergence line: a copy that keeps
	/// being pushed past the snap threshold by a diverged world used to write it every frame.</summary>
	private void ReportSnap(ulong itemId, float distance)
	{
		if (!_distanceLog.ShouldLog(ItemDistanceLog.Kind.Snap, itemId, distance, out var repeat))
		{
			_distanceLog.Repeated(ItemDistanceLog.Kind.Snap, itemId, distance);
			return;
		}

		_log.LogInformation(
			"[ItemPhysics] snap {Id} d={Dist:F1} (repeat {Repeat}{Suppressed}).",
			itemId,
			distance,
			repeat,
			OutstandingSuffix());
	}

	/// <summary>How many subjects the two lines are holding back — the context that says whether the
	/// storm is one stuck item or the whole world (empty when none).</summary>
	private string OutstandingSuffix()
	{
		var outstanding = _distanceLog.Outstanding;
		return outstanding == 0 ? "" : $", {outstanding} subject(s) held back";
	}

	/// <summary>
	/// The item's gap closed — if the window swallowed lines for it, say how many and how far it had
	/// drifted when the gap closed. The band is the one the window was keyed on (the last distance the
	/// divergence reported at), not this frame's near-zero distance, and ending the subject also re-arms
	/// its window so a divergence that returns here is news again.
	/// </summary>
	private void FinishDivergence(ulong itemId)
	{
		if (!_divergenceAt.Remove(itemId, out var last))
		{
			return;
		}

		if (!_distanceLog.Finished(ItemDistanceLog.Kind.Settle, itemId, last, out var suppressed))
		{
			return;
		}

		_log.LogInformation(
			"[ItemPhysics] settle {Id} recovered at d={Dist:F2} — {Suppressed} divergence line(s) suppressed while the gap stood still.",
			itemId,
			last,
			suppressed);
	}

	/// <summary>The follow table emptied (world teardown, layer change, session end): every
	/// window still open reports what it swallowed instead of leaving the story half-told.</summary>
	private void FlushOutstandingDivergences()
	{
		_distanceLog.Each(ItemDistanceLog.Kind.Settle, (key, suppressed, last) =>
			_log.LogInformation(
				"[ItemPhysics] settle {Id} divergence ended with the follow table — {Suppressed} divergence line(s) suppressed (last d={Dist:F2}).",
				key.ItemId,
				suppressed,
				last));
		_distanceLog.Each(ItemDistanceLog.Kind.Snap, (key, suppressed, last) =>
			_log.LogInformation(
				"[ItemPhysics] snap {Id} corrections ended with the follow table — {Suppressed} line(s) suppressed (last d={Dist:F1}).",
				key.ItemId,
				suppressed,
				last));
		_distanceLog.Clear();
		_divergenceAt.Clear();
	}

	/// <summary>The host's physics moved items — store the authoritative targets;
	/// the first tick for a still-frozen copy switches it to local physics and
	/// aligns it to the stream (same-phase start, no drop-off).</summary>
	private void OnRemoteItemMove(IReadOnlyList<WireItemMoveEntry> items)
	{
		foreach (var e in items)
		{
			if (_follow.UpdateTarget(e.ItemId, e.X, e.Y, e.VelX, e.VelY, e.Rotation, e.AngularVelocity))
			{
				StartLocalPhysics(e.ItemId, e);
			}
		}
	}

	/// <summary>A copy entering the stream for the first time: it may still be
	/// frozen (kinematic — dropped or materialized) — switch it to local physics
	/// and align it to the host's state once (start-point parity, the frozen
	/// wait's payoff). An already-simulating copy (target re-registered) just
	/// aligns once.</summary>
	private void StartLocalPhysics(ulong itemId, WireItemMoveEntry e)
	{
		var item = ItemApplication.FindWorldItem(itemId);
		if (item == null) // Unity object — == (not materialized yet — the next tick handles it)
		{
			return;
		}

		// A standing item object is another member's carried item incarnated locally, so the position
		// stream is not its source of truth (the data is): a move entry can still be in flight for its
		// id — the host streamed it while the data held that id as a world row, and the data has since
		// moved it into somebody's inventory — and switching the body to local physics or aligning the
		// position would write a world-item fact onto a non-authoritative copy. The target stays
		// registered for now; the next pump pass drops it, reading the same category (ItemWorldSync's
		// classifiers).
		if (StandingItems.Is(item))
		{
			return;
		}

		var rb = item.rb;
		var wasFrozen = rb.bodyType == RigidbodyType2D.Kinematic;
		if (wasFrozen)
		{
			rb.bodyType = RigidbodyType2D.Dynamic; // local physics takes over
			rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // aligns the game's throw (Body.cs:1664)
																			 // LiquidAffect.Start is gated off on kinematic bodies (LiquidAffectPatches —
																			 // the game destroys the component when bodyType != Dynamic and Item.Update
																			 // then NREs on the dead reference), so the component's private rb field was
																			 // never initialized; with the body live again the field must exist or
																			 // LiquidAffect.FixedUpdate NREs (LiquidAffect.cs:31). One-time backfill.
			var affect = item.GetComponent<LiquidAffect>();
			if (affect != null) // Unity object — ==
			{
				Traverse.Create(affect).Field("rb").SetValue(rb);
			}
		}

		item.transform.position = new Vector3(e.X, e.Y, 0f); // start-point parity
		item.transform.eulerAngles = new Vector3(0f, 0f, e.Rotation);
		rb.velocity = new Vector2(e.VelX, e.VelY);
		rb.angularVelocity = e.AngularVelocity;
		if (_starts.TryLog(0, Environment.TickCount, out var repeated))
		{
			_log.LogInformation("[ItemPhysics] play {Id} (from {State}, {Repeated} other starts).", itemId, wasFrozen ? "freeze" : "simulation", repeated);
		}
		else
		{
			_log.LogDebug("[ItemPhysics] play {Id} (from {State}).", itemId, wasFrozen ? "freeze" : "simulation");
		}
	}

	/// <summary>Isolate the guest's items to the ground layer: Item (7) collides
	/// ONLY with Ground (6). The moving piston also uses Ground and has its own
	/// guest-side exclusion. Host side keeps the full matrix. Applied while
	/// guest + session active, restored otherwise — idempotent.</summary>
	private void UpdateLayerIsolation()
	{
		var shouldIsolate = _session.Role == SessionRole.Guest && _session.SessionActive;
		if (shouldIsolate == _isolationApplied)
		{
			return;
		}

		_isolationApplied = shouldIsolate;
		for (var i = 0; i < 32; i++)
		{
			if (i != GroundLayer)
			{
				Physics2D.IgnoreLayerCollision(ItemLayer, i, shouldIsolate);
			}
		}
	}

	private void RestoreLayerIsolation()
	{
		if (!_isolationApplied)
		{
			return;
		}

		_isolationApplied = false;
		for (var i = 0; i < 32; i++)
		{
			if (i != GroundLayer)
			{
				Physics2D.IgnoreLayerCollision(ItemLayer, i, false);
			}
		}
	}
}
