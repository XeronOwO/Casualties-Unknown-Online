using System.Collections.Generic;
using UnityEngine;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

internal static class CeilingTurretTargeting
{
	// Local interest replaces the native camera's visibility trigger on a host.
	internal const float InterestRadius = 32f;

	internal static (Vector2 Position, Vector2 Velocity, bool CanFire)? Resolve(CeilingTurret turret, IReadOnlyList<EnemyTarget> candidates)
	{
		var origin = (Vector2)turret.transform.position;
		var bestDistance = InterestRadius * InterestRadius;
		EnemyTarget? aim = null;
		var haveNearbyPlayer = false;
		foreach (var candidate in candidates)
		{
			var offset = candidate.Position - origin;
			var distance = offset.sqrMagnitude;
			if (distance <= InterestRadius * InterestRadius)
			{
				haveNearbyPlayer = true;
			}

			if (!(distance <= bestDistance) || offset.y >= 0f || !candidate.Conscious
				|| (!turret.alwaysSee && !(candidate.Velocity.sqrMagnitude > 15f * 15f))
				|| !HasClearSight(turret.transform, origin, candidate.Position))
			{
				continue;
			}

			aim = candidate;
			bestDistance = distance;
		}

		return aim is { } target
			? (target.Position, target.Velocity, true)
			: haveNearbyPlayer ? (origin, Vector2.zero, false) : null;
	}

	private static bool HasClearSight(Transform turret, Vector2 origin, Vector2 target)
	{
		foreach (var hit in Physics2D.LinecastAll(origin, target, LayerMask.GetMask("Ground")))
		{
			if (hit.transform != turret)
			{
				return false;
			}
		}

		return true;
	}
}
