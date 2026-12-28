using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>
/// Pure layout for above-head nameplates. Kept in the Runtime (no UnityEngine
/// dependency) so the Online UI's nameplate positioning is covered by L0 unit
/// tests instead of requiring a live camera or game window.
///
/// <para>
/// The numbers are in whatever unit the caller asks in — the surface asks in the canvas's own units, the
/// unit its labels and its font sizes are in, which is screen pixels at a canvas scale of 1 (S6).
/// </para>
/// </summary>
public static class NameplateLayout
{
	/// <summary>The nameplate's horizontal box width, in the caller's units.</summary>
	public const float Width = 180f;

	/// <summary>The nameplate's vertical box height, in the caller's units.</summary>
	public const float Height = 24f;

	/// <summary>The gap left free between the projected head point and the bottom edge of the nameplate
	/// box, in the caller's units.</summary>
	public const float HeadGapPx = 8f;

	/// <summary>
	/// Places a nameplate directly above a projected head point, centered
	/// horizontally on that point.
	/// </summary>
	public static NameplateRect AboveHead(float headX, float headY) =>
		new(headX - (Width * 0.5f), headY - Height - HeadGapPx, Width, Height);

	/// <summary>Leave the head and raised limbs clear at any zoom. Keep the label on screen near the upper edge.</summary>
	public static NameplateRect ClearBody(NameplateRect box, float top) =>
		box with { Y = Math.Max(0f, Math.Min(box.Y, top - Height - HeadGapPx)) };

	/// <summary>Keep a name above its player without covering a temporary marker. Coordinates include TMP overflow.</summary>
	internal static NameplateRect ClearPings(NameplateRect box, float textWidth, float screenWidth, IReadOnlyList<NameplateRect> pings)
	{
		const float gap = 4f;
		var extra = Math.Max(0, (textWidth - box.Width) * 0.5f);
		var left = box.X - extra;
		var right = box.X + box.Width + extra;
		var top = box.Y;
		while (true)
		{
			var next = top;
			for (var i = 0; i < pings.Count; i++)
			{
				var obstacle = pings[i];
				if (left < obstacle.X + obstacle.Width && right > obstacle.X && IntersectsRow(obstacle))
				{
					next = Math.Min(next, obstacle.Y - box.Height - gap);
				}
			}
			if (next == top)
			{
				return box with { Y = top };
			}
			if (next < 0)
			{
				break;
			}
			top = next;
		}

		var before = Side(-1);
		var after = Side(1);
		var offset = -before < after ? before : after;
		return box with { X = box.X + (float.IsInfinity(offset) ? 0 : offset), Y = top };

		bool IntersectsRow(NameplateRect other) => top < other.Y + other.Height && top + box.Height > other.Y;

		float Side(int direction)
		{
			var shift = 0f;
			while (true)
			{
				var next = shift;
				for (var i = 0; i < pings.Count; i++)
				{
					var other = pings[i];
					if (left + shift < other.X + other.Width && right + shift > other.X && IntersectsRow(other))
					{
						next = direction < 0
							? Math.Min(next, other.X - right - gap)
							: Math.Max(next, other.X + other.Width - left + gap);
					}
				}
				if (left + next < 0 || right + next > screenWidth)
				{
					return direction * float.PositiveInfinity;
				}
				if (next == shift)
				{
					return shift;
				}
				shift = next;
			}
		}
	}
}
