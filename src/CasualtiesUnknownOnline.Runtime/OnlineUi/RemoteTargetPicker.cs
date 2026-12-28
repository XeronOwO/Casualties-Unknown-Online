using System.Collections.Generic;

namespace CasualtiesUnknownOnline.Runtime.OnlineUi;

/// <summary>Show the nearest hit by default. Keep other bodies under the same point reachable.</summary>
public static class RemoteTargetPicker
{
	public static IReadOnlyList<RemoteScreenTarget> Find(
		IReadOnlyList<RemoteScreenTarget> candidates,
		float mouseX,
		float mouseY)
	{
		var matches = new List<RemoteScreenTarget>();
		foreach (var candidate in candidates)
		{
			if (candidate.Contains(mouseX, mouseY))
			{
				matches.Add(candidate);
			}
		}

		matches.Sort((a, b) =>
		{
			var byDistance = DistanceSquared(a, mouseX, mouseY).CompareTo(DistanceSquared(b, mouseX, mouseY));
			return byDistance != 0 ? byDistance : a.SteamId.CompareTo(b.SteamId);
		});
		return matches;
	}

	private static float DistanceSquared(RemoteScreenTarget target, float mouseX, float mouseY)
	{
		var dx = target.X - mouseX;
		var dy = target.Y - mouseY;
		return (dx * dx) + (dy * dy);
	}
}
