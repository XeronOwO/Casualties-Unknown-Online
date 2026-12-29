using System.Collections.Generic;
using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// The guest-side world-item follow machine (PURE — no Unity, time and
/// positions are explicit inputs): the id → authoritative-target table the
/// host's adaptive stream feeds, and the per-frame decision (frozen / ease-to-rest
/// / velocity-sync / hard-snap) computed from the target and the copy's current
/// state. The GameAdapter's ItemPositionFollow owns the scene writes — this
/// machine is what the tests lock.
/// </summary>
internal sealed class ItemFollowDecision
{
	private readonly Dictionary<ulong, FollowTarget> _targets = [];

	internal int Count => _targets.Count;

	/// <summary>Live keys. The adapter defers removals until after iteration.</summary>
	internal IEnumerable<ulong> Keys => _targets.Keys;

	/// <summary>The stream delivered a target — store it and mark the copy
	/// playable (the first tick after a freeze switches it to local physics).
	/// Returns true when the target is NEW (the adapter's start-parity align
	/// runs once).</summary>
	internal bool UpdateTarget(ulong itemId, float x, float y, float velX, float velY, float rot, float angVel)
	{
		var isNew = !_targets.TryGetValue(itemId, out var t);
		if (isNew)
		{
			t = new FollowTarget();
			_targets[itemId] = t;
		}

		t!.X = x;
		t.Y = y;
		t.VelX = velX;
		t.VelY = velY;
		t.Rot = rot;
		t.AngVel = angVel;
		t.Mode = ItemMotionState.Classify(velX * velX + velY * velY, Abs(angVel));
		t.FreshMotion = t.Mode == FollowMode.Moving;
		if (t.Mode == FollowMode.Moving)
		{
			t.RestPose = null;
		}
		return isNew;
	}

	/// <summary>The first sample can already have been applied when the native body starts simulating.</summary>
	internal void Started(ulong itemId)
	{
		if (_targets.TryGetValue(itemId, out var target))
		{
			target.FreshMotion = false;
		}
	}

	/// <summary>The copy left the world domain (picked up / destroyed / no longer a
	/// world item) — stop following it.</summary>
	internal void Remove(ulong itemId) => _targets.Remove(itemId);

	/// <summary>All targets gone (session end, unbind).</summary>
	internal void Clear() => _targets.Clear();

	/// <summary>
	/// The adapter supplies the physics pose and the game's delta time. Without
	/// a stream target the copy stays frozen.
	/// </summary>
	internal FollowDecision Decide(ulong itemId, float curX, float curY, float deltaTime, float curRot = 0f)
	{
		if (!_targets.TryGetValue(itemId, out var t))
		{
			return default;
		}

		// Only the host can support a stack. Once it rests, ease from the last
		// displayed pose, not the displacement the guest solver adds every step.
		var (x, y, rotation) = t!.RestPose ?? (curX, curY, curRot);
		var dx = t.X - x;
		var dy = t.Y - y;
		var dist = Sqrt(dx * dx + dy * dy);
		var decision = new FollowDecision
		{
			Mode = t.Mode,
			Dist = dist,
			TargetX = t.X,
			TargetY = t.Y,
			TargetRot = t.Rot,
			VelX = t.VelX,
			VelY = t.VelY,
			AngVel = t.AngVel,
		};

		if (decision.Mode is FollowMode.Settled or FollowMode.Spinning)
		{
			var translate = dist > ItemMotionState.SettleSnapDistance;
			var angle = (t.Rot - rotation) % 360f;
			angle = angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
			var turn = t.Mode == FollowMode.Settled && Abs(angle) > ItemMotionState.SettleSnapDegrees;
			var k = Math.Clamp(deltaTime * ItemMotionState.SettleEaseRate, 0f, 1f);
			var displayRotation = t.Mode == FollowMode.Spinning ? curRot
				: turn && k < 1f ? rotation + angle * k : t.Rot;
			t.RestPose = (translate && k < 1f ? x + dx * k : t.X,
				translate && k < 1f ? y + dy * k : t.Y,
				displayRotation);
			decision = decision with
			{
				EaseToTarget = translate || turn,
				LogDivergence = dist > ItemMotionState.SettleLogDistance,
				EaseK = k,
				RestPose = t.RestPose.Value,
			};
		}
		else if (t.FreshMotion)
		{
			// A fast throw easily moves farther than the snap threshold in one stream interval.
			// Reusing this same sample would repeatedly undo legitimate motion and gravity.
			decision = decision with { ApplyMotion = true, HardSnap = dist > ItemMotionState.SnapDistance };
			t.FreshMotion = false;
		}

		return decision;
	}

	private static float Sqrt(float v) => (float)Math.Sqrt(v);

	private static float Abs(float v) => v < 0f ? -v : v;

	/// <summary>The host target and, while the centre rests, the guest's last displayed pose.</summary>
	private sealed class FollowTarget
	{
		public float X;
		public float Y;
		public float VelX;
		public float VelY;
		public float Rot;
		public float AngVel;
		public FollowMode Mode;
		public bool FreshMotion;
		public (float X, float Y, float Rotation)? RestPose;
	}
}
