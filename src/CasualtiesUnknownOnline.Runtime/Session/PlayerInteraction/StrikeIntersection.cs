using System;
using System.Numerics;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>
/// Intersect the swept native box or a zero-width ray with a posed limb.
/// Work in attack coordinates so a rotated limb does not gain a larger
/// target area. No physics is enabled on the remote player.
/// </summary>
internal struct StrikeIntersection(PlayerStrike strike)
{
	private readonly Vector2 _origin = new(strike.X, strike.Y);
	private readonly Vector2 _forward = new(strike.Dx, strike.Dy);
	private readonly Vector2 _normal = new(-strike.Dy, strike.Dx);
	private readonly float _back = strike.Wide ? -0.5f : 0f;
	private readonly float _front = strike.Reach + (strike.Wide ? 0.5f : 0f);
	private readonly float _width = strike.Wide ? 1.75f : 0f;

	internal float Distance { get; private set; } = float.PositiveInfinity;
	internal Vector2 Point { get; private set; }

	internal void Box(Vector2 center, Vector2 right, Vector2 up)
	{
		var relative = _origin - center;
		if (right.LengthSquared() > 0f && up.LengthSquared() > 0f
			&& Math.Abs(Vector2.Dot(relative, right)) <= right.LengthSquared()
			&& Math.Abs(Vector2.Dot(relative, up)) <= up.LengthSquared())
		{
			Consider(0, 0);
		}
		var a = center - right - up;
		var b = center + right - up;
		var c = center + right + up;
		var d = center - right + up;
		Edge(a, b);
		Edge(b, c);
		Edge(c, d);
		Edge(d, a);
	}

	internal void Circle(Vector2 center, float radius)
	{
		var delta = center - _origin;
		var y = Vector2.Dot(delta, _normal);
		var nearest = Math.Clamp(y, -_width, _width);
		var left = radius * radius - (nearest - y) * (nearest - y);
		if (left < 0)
		{
			return;
		}
		var half = MathF.Sqrt(left);
		var x = Vector2.Dot(delta, _forward);
		if (x + half >= _back)
		{
			Consider(Math.Max(_back, x - half), nearest);
		}
	}

	internal void Edge(Vector2 a, Vector2 b)
	{
		var relative = a - _origin;
		var x = Vector2.Dot(relative, _forward);
		var y = Vector2.Dot(relative, _normal);
		var dx = Vector2.Dot(b - a, _forward);
		var dy = Vector2.Dot(b - a, _normal);
		var low = 0f;
		var high = 1f;
		if (Clip(x, dx, _back, _front, ref low, ref high)
			&& Clip(y, dy, -_width, _width, ref low, ref high))
		{
			var t = dx >= 0 ? low : high;
			Consider(Math.Clamp(x + dx * t, _back, _front), Math.Clamp(y + dy * t, -_width, _width));
		}
	}

	private static bool Clip(float start, float delta, float min, float max, ref float low, ref float high)
	{
		if (Math.Abs(delta) < 0.000001f)
		{
			return start >= min && start <= max;
		}
		var a = (min - start) / delta;
		var b = (max - start) / delta;
		low = Math.Max(low, Math.Min(a, b));
		high = Math.Min(high, Math.Max(a, b));
		return low <= high;
	}

	private void Consider(float along, float across)
	{
		if (along < Distance && along <= _front)
		{
			Distance = along;
			Point = _origin + _forward * along + _normal * across;
		}
	}
}
