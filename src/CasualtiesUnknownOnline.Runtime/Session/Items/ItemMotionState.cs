using System;

namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>
/// The position-domain motion thresholds (PURE — no Unity): the settled
/// criterion shared by the host's stream throttle and the guest's follow
/// decision, the guest's snap/ease thresholds and the ease rate. Physics
/// quantities are inputs (velocity sqrMagnitude, |angular velocity|, distance)
/// — the GameAdapter computes them from the rigidbodies/transforms and feeds
/// them in. One definition of "settled" keeps the two sides' decisions from
/// drifting apart.
/// </summary>
internal static class ItemMotionState
{
	/// <summary>Velocity below this sqrMagnitude counts as at rest (ItemPositionAuthority's noise floor).</summary>
	internal const float SettledVelocitySqr = 0.01f;

	/// <summary>|angular velocity| below this counts as at rest (no spin).</summary>
	internal const float SettledAngularVelocity = 0.1f;

	/// <summary>Position divergence beyond this many units hard-snaps the guest's copy to the host's state (clearing local inertia).</summary>
	internal const float SnapDistance = 3f;

	/// <summary>A settled copy with a residual gap larger than this eases toward the host's spot — the final rest state must converge.</summary>
	internal const float SettleSnapDistance = 0.05f;

	/// <summary>Close the last fraction of a degree independently of the position gap.</summary>
	internal const float SettleSnapDegrees = 0.1f;

	/// <summary>The settled ease's convergence rate per second (the Lerp coefficient = clamp01(deltaTime × rate)).</summary>
	internal const float SettleEaseRate = 12f;

	/// <summary>A settled copy diverged more than this is worth a diagnostic line (a real divergence, not residual jitter).</summary>
	internal const float SettleLogDistance = 0.5f;

	/// <summary>
	/// The distance resolution the divergence line's repetition window keys on: gaps within
	/// <see cref="DivergenceKeyResolution"/> of each other count as the SAME divergence, so a
	/// standing gap costs one window of lines instead of one line per frame. The first line is
	/// reported at full <c>F2</c> precision, so nothing is lost by bucketing the key.
	/// </summary>
	internal const float DivergenceKeyResolution = 0.05f;

	/// <summary>The bucket a reported distance keys on (see <see cref="DivergenceKeyResolution"/>).</summary>
	internal static int DivergenceKeyDistance(float distance) =>
		(int)Math.Round(distance / DivergenceKeyResolution, MidpointRounding.AwayFromZero);

	/// <summary>Spin needs the full-rate stream but does not release a supported centre to gravity.</summary>
	internal static FollowMode Classify(float velocitySqrMagnitude, float angularVelocityAbs) =>
		velocitySqrMagnitude >= SettledVelocitySqr ? FollowMode.Moving
		: angularVelocityAbs >= SettledAngularVelocity ? FollowMode.Spinning
		: FollowMode.Settled;

	/// <summary>The settled criterion: velocity below the noise floor AND no spin — used by
	/// the host's throttle (decides the 1 Hz re-align round) and the guest's follow (decides
	/// the ease-to-rest mode) alike.</summary>
	internal static bool IsSettled(float velocitySqrMagnitude, float angularVelocityAbs, bool simulated = true)
	{
		// A rigidbody that is NOT simulating is at rest by definition: Unity leaves its last velocity in place instead of
		// zeroing it, so a placed item's stale value read as "moving" forever. Measured 2026-11-02 on a generated world:
		// 355 standalone items, only 12 of them simulated, and 200 of the non-simulated ones reporting velocities up to
		// 14.6 units/s — which kept the world-item stream at full rate (~7.5 KB every frame) with everything lying still.
		if (!simulated)
		{
			return true;
		}

		return Classify(velocitySqrMagnitude, angularVelocityAbs) == FollowMode.Settled;
	}
}
