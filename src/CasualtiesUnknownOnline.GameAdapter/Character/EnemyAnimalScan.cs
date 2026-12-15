using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.GameAdapter.WorldGen;
using CasualtiesUnknownOnline.Runtime.Protocol;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>
/// Populates the tracked animals from the active scene at generation, restore
/// and guest adoption. This includes animals with a deferred Start and copies
/// that survived a roster reset. Between these boundaries the host captures from
/// the tracked set, with new animals registered by BuildingEntity.Start.
/// <para>
/// The scan is the ACTIVE scene: an object deactivated for destruction is
/// deliberately outside it (see <c>EnemyRosterBinder.DestroyCopy</c>), and an
/// inactive animal the generation left behind would not be seen at the edge — no
/// such animal was observed, and the batch reads the edge count.
/// </para>
/// </summary>
internal static class EnemyAnimalScan
{
	/// <summary>Moving traders and burrowing elders retain their placement hint through capture, adoption and restore.</summary>
	internal static NetVector2 RosterMatchPosition(BuildingEntity entity)
	{
		if (GeneratedElders.OriginOf(entity) is { } origin)
		{
			return origin.ToNetVector2();
		}

		if (entity.TryGetComponent<TraderScript>(out var trader))
		{
			return TraderLocator.OriginOf(trader).ToNetVector2();
		}

		var current = entity.transform.position;
		return new NetVector2(current.x, current.y);
	}

	/// <summary>Every animal in the scene right now. One frame's scan, never a long-lived list: the game destroys and creates these objects freely. Sort the animals only to preserve the previous instance-id order.</summary>
	internal static List<BuildingEntity> InScene() =>
		[..
			Object.FindObjectsByType<BuildingEntity>(FindObjectsSortMode.None)
				.Where(static entity => entity.animal)
				.OrderBy(static entity => entity.GetInstanceID()),
		];

	/// <summary>
	/// The tracked set ∪ a live scene scan, with the destroyed entries pruned and
	/// the survivors recorded in <paramref name="tracked"/> so the next pass starts
	/// from the union. The scan is the safety net for a <c>Start</c> that has not
	/// run yet and for a set some boundary cleared while the copies are still in
	/// the scene.
	/// </summary>
	internal static List<BuildingEntity> Union(HashSet<BuildingEntity> tracked)
	{
		tracked.RemoveWhere(static entity => entity == null); // Unity object — ==
		var union = new HashSet<BuildingEntity>(tracked);
		foreach (var entity in InScene())
		{
			union.Add(entity);
		}

		foreach (var entity in union)
		{
			tracked.Add(entity);
		}

		return [.. union];
	}
}
