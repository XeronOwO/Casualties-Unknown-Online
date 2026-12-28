using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.Session.World;

internal static class SpectatorTargets
{
	/// <summary>Try each other member once in session order. A failed switch leaves the camera alone.</summary>
	internal static bool TryCycle(IEnumerable<ulong> peers, ulong current, int direction, Func<ulong, bool> tryWatch)
	{
		if (direction == 0)
		{
			return false;
		}

		var ids = new List<ulong>(peers);
		var step = direction < 0 ? -1 : 1;
		var start = ids.IndexOf(current);
		for (var offset = 1; offset <= ids.Count; offset++)
		{
			var index = start < 0
				? (step > 0 ? offset - 1 : ids.Count - offset)
				: ((start + (step * offset)) % ids.Count + ids.Count) % ids.Count;
			if (ids[index] != current && tryWatch(ids[index]))
			{
				return true;
			}
		}

		return false;
	}
}
