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
/// and the stream soft-corrects them (velocity sync per sample, hard snap past
/// a distance threshold). Copies start kinematic and switch to local physics
/// on their first stream tick. The releasing guest starts fast throws at
/// launch. Backdated samples on the same path must not replay that flight. The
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

	private readonly ItemDistanceLog _corrections = new(log);

	/// <summary>The layer isolation is applied while guest + session active — state-driven edge (idempotent).</summary>
	private bool _isolationApplied;

	internal void BindToSession() => _items.ItemMoveReceived += OnRemoteItemMove;

	internal void Unbind()
	{
		_items.ItemMoveReceived -= OnRemoteItemMove;
		ResetTargets("session ended");
		RestoreLayerIsolation();
	}

	internal void ResetTargets(string reason)
	{
		_follow.Clear();
		_guard.Clear();
		_corrections.Reset(reason);
	}

	internal void Update()
	{
		UpdateLayerIsolation();
		if (_follow.Count == 0)
		{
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
				_corrections.End(key, "left the world");
				continue;
			}

			var rb = item.rb;
			if (rb.bodyType == RigidbodyType2D.Static)
			{
				// The support owns this pose. Wait for a fresh sample after detachment.
				(removed ??= []).Add(key);
				_corrections.End(key, "attached to support");
				continue;
			}

			var transform = item.transform;
			var position = transform.position;
			var rotation = transform.eulerAngles.z;
			var d = _follow.Decide(key, position.x, position.y, deltaTime, rotation);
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
					_corrections.Settle(key, d.Dist, d.Dist * (1f - d.EaseK));
				}
				else
				{
					_corrections.End(key, "within tolerance");
				}
			}
			else if (d.ApplyMotion)
			{
				// Correct once per received sample. Gravity, travel and rotation continue between packets.
				rb.velocity = new Vector2(d.VelX, d.VelY);
				rb.angularVelocity = d.AngVel;
				if (d.HardSnap)
				{
					transform.position = new Vector3(d.TargetX, d.TargetY, 0f);
					transform.eulerAngles = new Vector3(0f, 0f, d.TargetRot);
					_corrections.Snap(key, d.Dist);
				}
				else
				{
					_corrections.End(key, "motion resumed");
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

	/// <summary>The host's physics moved items — store the authoritative targets;
	/// the first tick for a still-frozen copy switches it to local physics and
	/// aligns it to the stream (same-phase start, no drop-off).</summary>
	private void OnRemoteItemMove(IReadOnlyList<WireItemMoveEntry> items)
	{
		foreach (var e in items)
		{
			if (ItemInstanceId.IsAheadOfSample(e.ItemId, e.X, e.Y, e.VelX, e.VelY))
			{
				_follow.Remove(e.ItemId);
				_corrections.End(e.ItemId, "local launch");
				continue;
			}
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

		// A purchase or pickup can reach a slot before its first world move arrives.
		// Apply the same custody check as Update before touching the transform or body.
		if (!ItemWorldSync.IsStandaloneWorldItem(item))
		{
			_follow.Remove(itemId);
			_guard.Remove(itemId);
			return;
		}

		var rb = item.rb;
		if (rb.bodyType == RigidbodyType2D.Static)
		{
			_follow.Remove(itemId);
			return;
		}
		var wasFrozen = rb.bodyType == RigidbodyType2D.Kinematic;
		if (wasFrozen)
		{
			StartSimulation(item);
		}

		item.transform.position = new Vector3(e.X, e.Y, 0f); // start-point parity
		item.transform.eulerAngles = new Vector3(0f, 0f, e.Rotation);
		rb.velocity = new Vector2(e.VelX, e.VelY);
		rb.angularVelocity = e.AngularVelocity;
		_follow.Started(itemId);
		_log.LogInformation("[ItemPhysics] play {Id} (from {State}).", itemId, wasFrozen ? "freeze" : "simulation");
	}

	internal static void StartSimulation(Item item)
	{
		var rb = item.rb;
		rb.bodyType = RigidbodyType2D.Dynamic;
		rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
		// LiquidAffect.Start is skipped while kinematic. Set the reference before FixedUpdate.
		var affect = item.GetComponent<LiquidAffect>();
		if (affect != null) // Unity object — ==
		{
			Traverse.Create(affect).Field("rb").SetValue(rb);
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
