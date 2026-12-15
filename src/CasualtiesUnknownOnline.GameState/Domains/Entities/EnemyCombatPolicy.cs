using System;
using System.Collections.Generic;

namespace CasualtiesUnknownOnline.GameState.Domains.Entities;

/// <summary>Host observations choose the enemy's action. Each player judges contact on their own screen.</summary>
public static class EnemyCombatPolicy
{
	public const float SpiderBiteRange = 1.5f;
	public const float CrystalCloseRange = 64f;
	public const float ItemContactRange = 50f;

	public static EnemyTargetFact? SelectNearest(IReadOnlyList<EnemyTargetFact> players, (float X, float Y) origin,
		float range, bool requireBody = false, bool remoteOnly = false)
	{
		EnemyTargetFact? nearest = null;
		var limit = range;
		for (var i = 0; i < players.Count; i++)
		{
			var player = players[i];
			if (player.PlayerId == 0 || (requireBody && !player.HasBody) || (remoteOnly && player.IsLocal))
			{
				continue;
			}

			var distance = Distance(origin, player.Position);
			if (distance < limit || (distance == limit && nearest is { } current && Prefer(player, current)))
			{
				nearest = player;
				limit = distance;
			}
		}

		return nearest;
	}

	// The native query can hit a limb on the edge of its radius. Preserve that exact point on a tie.
	public static EnemyTargetFact? CloserRemote(IReadOnlyList<EnemyTargetFact> players, (float X, float Y) origin,
		float range, (float X, float Y)? nativeHit)
	{
		var limit = nativeHit is { } point ? Math.Min(range, Distance(origin, point)) : range;
		return SelectNearest(players, origin, limit, remoteOnly: true);
	}

	public static EnemyTargetFact? SelectBiteVictim(IReadOnlyList<EnemyTargetFact> players, (float X, float Y) origin,
		float biteCooldown, float stunTime) => biteCooldown <= 0f && stunTime <= 0f
			? SelectNearest(players, origin, SpiderBiteRange) : null;

	// Supply the native item branch with a remote distance only when it would skip the local body.
	public static float ItemContactDistance(IReadOnlyList<EnemyTargetFact> players, (float X, float Y) origin,
		float localDistance)
	{
		if (localDistance < ItemContactRange)
		{
			return localDistance;
		}

		var nearest = SelectNearest(players, origin, ItemContactRange, remoteOnly: true);
		return nearest is { } player ? Distance(origin, player.Position) : localDistance;
	}

	private static bool Prefer(EnemyTargetFact candidate, EnemyTargetFact current) =>
		candidate.IsLocal != current.IsLocal ? candidate.IsLocal : candidate.PlayerId < current.PlayerId;

	private static float Distance((float X, float Y) a, (float X, float Y) b)
	{
		var dx = a.X - b.X;
		var dy = a.Y - b.Y;
		return (float)Math.Sqrt(dx * dx + dy * dy);
	}
}
