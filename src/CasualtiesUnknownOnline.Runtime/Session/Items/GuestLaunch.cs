namespace CasualtiesUnknownOnline.Runtime.Session.Items;

/// <summary>The releasing guest can be a round trip ahead of a fast throw. A matching drop
/// acknowledges that same launch. The first sample outside its flight ends prediction.</summary>
internal sealed class GuestLaunch(float x, float y, float vx, float vy, int started)
{
	// At this speed one tenth of a second of travel already crosses the position snap threshold.
	private const float Fast = ItemMotionState.SnapDistance * 10f;
	private readonly float _speedSquared = vx * vx + vy * vy;
	private bool _acknowledged;

	internal static bool Predict(float vx, float vy) => vx * vx + vy * vy >= Fast * Fast;

	internal bool Acknowledge(float originX, float originY, float speedX, float speedY, int now)
	{
		if (_acknowledged || unchecked((uint)(now - started)) > 500
			|| originX != x || originY != y || speedX != vx || speedY != vy)
		{
			return false;
		}
		_acknowledged = true;
		return true;
	}

	internal bool Ahead(float localX, float localY, float hostX, float hostY, float speedX, float speedY, int now)
	{
		// Never hide a stop, a deflection, a sideways correction or an unrelated later move.
		var speedSquared = speedX * speedX + speedY * speedY;
		var along = vx * speedX + vy * speedY;
		if (unchecked((uint)(now - started)) > 2000 || along < _speedSquared * 0.7f
			|| along > _speedSquared * 1.3f || along * along < _speedSquared * speedSquared * 0.9f)
		{
			return false;
		}
		var dx = localX - hostX;
		var dy = localY - hostY;
		var lead = dx * speedX + dy * speedY;
		var cross = dx * speedY - dy * speedX;
		return lead > 0f && lead <= speedSquared * 0.5f
			&& cross * cross <= ItemMotionState.SnapDistance * ItemMotionState.SnapDistance * speedSquared;
	}
}
