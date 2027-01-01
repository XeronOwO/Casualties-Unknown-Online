using System;
using System.Linq;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// A free ragdoll keeps the owner's world-space limb poses. A carried one
/// takes the same shape to the carrier's current position on this screen.
/// </summary>
internal static class RagdollPoseApplication
{
	internal static void Apply(Body body, PlayerEntity entity, RemoteBodyDriver? driver)
	{
		var poses = entity.LimbPoses;
		if (body.standing || body.sleeping || poses is not { Count: > 0 })
		{
			if (driver != null) // Unity object — ==
			{
				driver.RagdollPoseActive = false;
				driver.LimbAnchor.Clear();
			}

			return;
		}

		// A tick replaces the whole shape, captured in the same parents-first
		// order the poses are written in: a nested limb is measured after the
		// parent whose move it inherits, and a reading can never mix two ticks.
		if (driver != null) // Unity object — ==
		{
			driver.LimbAnchor.Clear();
		}

		// World-space writes must happen parents-first: when visible limbs are
		// nested, setting a child's world transform before its parent would be
		// shifted by the parent's subsequent move. Sorting by transform depth
		// makes the application order-independent of the stream's limb order.
		foreach (var pose in poses.OrderBy(p => LimbDepth(body, p)))
		{
			if (pose.Index < 0 || pose.Index >= body.limbs.Length)
			{
				continue;
			}

			var limb = body.limbs[pose.Index];
			if (limb == null) // Unity object — ==
			{
				continue;
			}

			var position = new Vector3(pose.WorldPosition.X, pose.WorldPosition.Y, 0f);
			if (driver != null && driver.IsCarriedRider)
			{
				// Interpolating the root alone would bend the pose by up to a whole
				// packet of movement. The mount places it again after both bodies update.
				driver.LimbAnchor.Capture(pose.Index, position.x, position.y,
					entity.Position.X, entity.Position.Y, entity.IsRight);
				var root = body.transform.position;
				driver.LimbAnchor.TryTarget(driver.LimbAnchor.Count - 1, root.x, root.y,
					out _, out position.x, out position.y, body.isRight);
			}

			var rotation = Quaternion.Euler(0f, 0f, pose.RotationZ);
			limb.transform.position = position;
			limb.transform.rotation = rotation;
			// Keep the frozen Rigidbody2D state aligned too: some game logic
			// reads limb.rb.position/rotation even on a render clone.
			limb.rb.position = position;
			limb.rb.rotation = pose.RotationZ;
		}

		if (driver != null) // Unity object — ==
		{
			driver.RagdollPoseActive = true;
		}
	}

	/// <summary>Follow late movement, turns and clearance changes without waiting for another pose packet.</summary>
	internal static void FollowPinnedRoot(Body body)
	{
		if (!body.TryGetComponent<RemoteBodyDriver>(out var driver) || !driver.IsCarriedRider || !driver.RagdollPoseActive)
		{
			return;
		}

		var anchor = driver.LimbAnchor;
		var root = body.transform.position;
		for (var order = 0; order < anchor.Count; order++)
		{
			if (!anchor.TryTarget(order, root.x, root.y, out var index, out var x, out var y, body.isRight)
				|| index < 0 || index >= body.limbs.Length)
			{
				continue;
			}

			var limb = body.limbs[index];
			if (limb == null)
			{
				continue;
			}

			var position = new Vector3(x, y, limb.transform.position.z);
			limb.transform.position = position;
			limb.rb.position = position;
		}
	}

	/// <summary>Check the visible transforms separately after placement, including nested limbs.</summary>
	internal static void MeasurePinnedRootSeparation(Body body)
	{
		var driver = body.GetComponent<RemoteBodyDriver>();
		if (driver == null // Unity object — ==
			|| !CarriedLimbAnchor.ShouldMeasureAgainstPinnedRoot(driver.IsCarriedRider, driver.RagdollPoseActive))
		{
			return;
		}

		var anchor = driver.LimbAnchor;
		if (anchor.IsEmpty)
		{
			return;
		}

		var root = body.transform.position;
		var separation = 0f;
		for (var order = 0; order < anchor.Count; order++)
		{
			if (!anchor.TryTarget(order, root.x, root.y, out var index, out var x, out var y, body.isRight)
				|| index < 0
				|| index >= body.limbs.Length)
			{
				continue;
			}

			var limb = body.limbs[index];
			if (limb == null) // Unity object — ==
			{
				continue;
			}

			var position = limb.transform.position;
			var deltaX = position.x - x;
			var deltaY = position.y - y;
			var distance = (float)Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY));
			if (distance > separation)
			{
				separation = distance;
			}
		}

		if (separation > driver.LimbSeparationWindowMax)
		{
			driver.LimbSeparationWindowMax = separation;
		}
	}

	private static int LimbDepth(Body body, PlayerLimbPose pose)
	{
		if (pose.Index < 0 || pose.Index >= body.limbs.Length)
		{
			return 0;
		}

		var limb = body.limbs[pose.Index];
		if (limb == null) // Unity object — ==
		{
			return 0;
		}

		var depth = 0;
		var current = limb.transform.parent;
		while (current != null)
		{
			depth++;
			current = current.parent;
		}

		return depth;
	}
}
