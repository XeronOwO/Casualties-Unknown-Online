using System;

namespace CasualtiesUnknownOnline.Runtime.GameAdapter;

/// <summary>Find the first entrance from above, then search around that entrance, not another cave below it.</summary>
internal static class LayerLanding
{
	// At 0.020 the floor itself can touch the expanded overlap box when the measured
	// tile surface rounds down by one float step. Use the same gap for the body and probe.
	internal static float CenterY(float surface, float halfHeight, float edge) => surface + halfHeight + edge + 0.025f;

	internal static (int X, float Feet)? Find(int halfHeight, Func<int, bool> clear, Func<int, int, float?> floor)
	{
		// Body.PlaceBody stops at the first overlap *after* a clear run.
		var y = halfHeight;
		while (y > -halfHeight && !clear(y))
		{
			y--;
		}

		while (y > -halfHeight && clear(y))
		{
			y--;
		}

		if (y <= -halfHeight)
		{
			return null;
		}

		const int radius = 12;
		for (var distance = 0; distance <= radius; distance++)
		{
			for (var dy = 0; dy <= distance; dy++)
			{
				var dx = distance - dy;
				var row = y + 1 + dy;
				var found = Probe(dx, row) ?? (dy == 0 ? null : Probe(dx, y + 1 - dy));
				if (found.HasValue)
				{
					return found;
				}
			}
		}

		return null;

		(int X, float Feet)? Probe(int dx, int row)
		{
			if (floor(dx, row) is { } right)
			{
				return (dx, right);
			}

			return dx != 0 && floor(-dx, row) is { } left ? (-dx, left) : null;
		}
	}
}
