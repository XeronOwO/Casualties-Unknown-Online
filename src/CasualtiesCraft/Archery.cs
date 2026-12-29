using System;

namespace CasualtiesCraft;

internal static class Archery
{
	internal const float Grace = 0.05f;
	internal const float StrikeSpeed = 30f;
	internal const int Released = 4;

	internal static bool Shaft(string id) => id is "arrow" or "plasticarrow";

	internal static int OtherHand(int slot) => slot switch
	{
		0 => 1,
		1 => 0,
		_ => -1
	};

	internal static bool CanLoad(string id, bool visible, bool unrestricted) =>
		visible || id == "rechargebelt" || unrestricted;

	internal static float Tension(float seconds, float strengthFromTen) =>
		Math.Clamp(seconds * (1f + strengthFromTen * 0.1f), 0f, 1f);

	internal static int Frame(float tension) => tension < 0.33f ? 1 : tension < 0.66f ? 2 : 3;

	internal static bool CanHit(ulong shooter, ulong target, bool self, bool others) =>
		target != 0 && shooter != 0 && (target == shooter ? self : others);

	// The endpoint can already be at rest against a wall. Use the speed before the crossing.
	internal static bool SweptForward(float vx, float vy, float dx, float dy) =>
		vx * vx + vy * vy > StrikeSpeed * StrikeSpeed && vx * dx + vy * dy > 0f;

	internal static float RelativeSpeed(float vx, float vy, float bodyX, float bodyY)
	{
		var dx = vx - bodyX;
		var dy = vy - bodyY;
		return MathF.Sqrt(dx * dx + dy * dy);
	}

	internal static float Damage(float power, float relativeSpeed, float condition) =>
		power * (1f + relativeSpeed) * 0.03f * (0.5f + Math.Clamp(condition, 0f, 1f) * 0.5f);

	internal static float AfterWall(float condition, float damage) =>
		Math.Max(0f, condition - Math.Min(0.8f, damage / 1000f));
}
