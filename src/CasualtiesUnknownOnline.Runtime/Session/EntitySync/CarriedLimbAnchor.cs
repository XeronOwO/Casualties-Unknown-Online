using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.EntitySync;

/// <summary>
/// A carried body's pose relative to the root published with its limbs.
/// Store offsets facing right so a local turn can precede the rider's next packet.
/// </summary>
public sealed class CarriedLimbAnchor
{
	private readonly List<int> _limbIndices = [];
	private readonly List<float> _offsetX = [];
	private readonly List<float> _offsetY = [];

	/// <summary>Only a carried exact pose follows a separate visual anchor.</summary>
	public static bool ShouldMeasureAgainstPinnedRoot(bool isCarriedRider, bool hasExactLimbPose) =>
		isCarriedRider && hasExactLimbPose;

	/// <summary>Whether no shape is captured (no exact limb pose is being rendered).</summary>
	public bool IsEmpty => _limbIndices.Count == 0;

	/// <summary>Number of limbs in the captured shape, in application order.</summary>
	public int Count => _limbIndices.Count;

	/// <summary>Discard a replaced pose or a completed ride.</summary>
	public void Clear()
	{
		_limbIndices.Clear();
		_offsetX.Clear();
		_offsetY.Clear();
	}

	/// <summary>Record one limb in parents-first order, using the root from the same sample.</summary>
	public void Capture(int limbIndex, float limbX, float limbY, float rootX, float rootY, bool facingRight = true)
	{
		_limbIndices.Add(limbIndex);
		_offsetX.Add(facingRight ? limbX - rootX : rootX - limbX);
		_offsetY.Add(limbY - rootY);
	}

	/// <summary>
	/// The world position the captured limb at <paramref name="order"/> would be
	/// rendered at if it followed the body root rigidly — the reference a
	/// rendered limb is measured against for a root at
	/// (<paramref name="rootX"/>, <paramref name="rootY"/>).
	/// </summary>
	public bool TryTarget(int order, float rootX, float rootY, out int limbIndex, out float x, out float y, bool facingRight = true)
	{
		if (order < 0 || order >= _limbIndices.Count)
		{
			limbIndex = 0;
			x = 0f;
			y = 0f;
			return false;
		}

		limbIndex = _limbIndices[order];
		x = rootX + (facingRight ? _offsetX[order] : -_offsetX[order]);
		y = _offsetY[order] + rootY;
		return true;
	}
}
