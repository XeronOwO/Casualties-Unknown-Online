using System.Collections.Generic;
using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// The guest-side world-item follow machine (PURE — no Unity, time and
/// positions are explicit inputs): the id → authoritative-target table the
/// host's 10 Hz stream feeds, and the per-frame decision (frozen / ease-to-rest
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
		t.Settled = ItemMotionState.IsSettled(velX * velX + velY * velY, Abs(angVel));
		if (!t.Settled)
		{
			t.RestPose = null;
		}
		return isNew;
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
			Mode = t.Settled ? FollowMode.Settled : FollowMode.Moving,
			Dist = dist,
			TargetX = t.X,
			TargetY = t.Y,
			TargetRot = t.Rot,
			VelX = t.VelX,
			VelY = t.VelY,
			AngVel = t.AngVel,
		};

		if (decision.Mode == FollowMode.Settled)
		{
			var translate = dist > ItemMotionState.SettleSnapDistance;
			var angle = (t.Rot - rotation) % 360f;
			angle = angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
			var turn = Abs(angle) > ItemMotionState.SettleSnapDegrees;
			var k = Math.Clamp(deltaTime * ItemMotionState.SettleEaseRate, 0f, 1f);
			t.RestPose = (translate && k < 1f ? x + dx * k : t.X,
				translate && k < 1f ? y + dy * k : t.Y,
				turn && k < 1f ? rotation + angle * k : t.Rot);
			decision = decision with
			{
				EaseToTarget = translate || turn,
				LogDivergence = dist > ItemMotionState.SettleLogDistance,
				EaseK = k,
				RestPose = t.RestPose.Value,
			};
		}
		else
		{
			decision = decision with { HardSnap = dist > ItemMotionState.SnapDistance };
		}

		return decision;
	}

	private static float Sqrt(float v) => (float)Math.Sqrt(v);

	private static float Abs(float v) => v < 0f ? -v : v;

	/// <summary>The host target and, only while continuously settled, the guest's last rest pose.</summary>
	private sealed class FollowTarget
	{
		public float X;
		public float Y;
		public float VelX;
		public float VelY;
		public float Rot;
		public float AngVel;
		public bool Settled;
		public (float X, float Y, float Rotation)? RestPose;
	}
}
