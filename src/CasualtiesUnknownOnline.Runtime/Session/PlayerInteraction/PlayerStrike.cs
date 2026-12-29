using System;

namespace CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction;

/// <summary>Distance and direction come from the actual native strike, including each pellet's spread.</summary>
public readonly record struct PlayerStrike(StrikeKind Kind, float X, float Y, float Dx, float Dy, float Reach, float Power, float Impulse)
{
	public bool Wide => Kind is not (StrikeKind.Tool or StrikeKind.Bullet);

	internal bool Valid => Kind is >= StrikeKind.Fist and <= StrikeKind.Bullet
		&& Math.Abs(X) <= 100000 && Math.Abs(Y) <= 100000
		&& Dx * Dx + Dy * Dy is >= 0.99f and <= 1.01f
		&& Reach > 0 && Reach <= (Kind == StrikeKind.Bullet ? 200f : 12f)
		&& Power is > 0 and <= 100000 && Impulse is >= 0 and <= 10000;

	internal float Distance(float x, float y) => (x - X) * Dx + (y - Y) * Dy;

	internal bool Contains(int limb, float x, float y)
	{
		var along = Distance(x, y);
		var across = Math.Abs((x - X) * Dy - (y - Y) * Dx);
		var end = Wide ? 0.51f : 0.02f;
		return limb is >= 0 and < 64 && along >= -end && along <= Reach + end
			&& across <= (Wide ? 1.76f : 0.02f);
	}
}
