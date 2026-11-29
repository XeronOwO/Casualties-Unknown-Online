using System;
using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.EntitySync;
using HarmonyLib;
using Microsoft.Extensions.Logging;
using UnityEngine;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace CasualtiesUnknownOnline.GameAdapter.Character;

/// <summary>Applies the saved host roster before the first capture of the continued layer.</summary>
internal static class EnemyRosterRestore
{
	private static readonly AccessTools.FieldRef<BuildingEntity, float> Health =
		AccessTools.FieldRefAccess<BuildingEntity, float>("_health");

	internal static void Apply(
		EnemyRosterPersistence persistence,
		EnemyRosterPersistence.RestoreRoster roster,
		IReadOnlyList<BuildingEntity> animals,
		Func<BuildingEntity, string> prefabOf,
		Action<BuildingEntity, EnemyRosterPersistence.RestoreEntry> bind,
		Action<BuildingEntity> discard,
		ILogger log)
	{
		var generated = roster.Entries.Where(entry => !entry.State.RuntimeSpawned).ToArray();
		var rows = generated.Select(entry => new EnemyRosterAdoption.RosterRow(
			IdOf(entry), entry.State.PrefabId, entry.Placement.Spawn.ToNetVector2(), entry.Placement.Position.ToNetVector2(), null)).ToArray();
		var copies = animals.Select((entity, index) => new EnemyRosterAdoption.LocalCopy(
			index, prefabOf(entity), new NetVector2(entity.transform.position.x, entity.transform.position.y), null)).ToArray();
		var plan = EnemyRosterAdoption.Plan(rows, copies);
		var refused = new List<string>();
		foreach (var pair in plan.Pairs)
		{
			ApplyBody(animals[pair.CopyIndex], generated[pair.RowIndex], bind);
		}

		var missing = plan.MaterializeRows.Concat(plan.Unresolved.Select(row => row.RowIndex))
			.Select(index => generated[index]).Concat(roster.Entries.Where(entry => entry.State.RuntimeSpawned));
		foreach (var entry in missing)
		{
			var target = entry.Placement.Position;
			var body = RuntimeEntityFactory.TryCreate(entry.State.PrefabId, new Vector2(target.X, target.Y), log, "EnemyRestore");
			if (body == null || !body.animal) // Unity object — ==
			{
				EnemyRosterBinder.DestroyCopy(body);
				persistence.RecordUnplaced(entry);
				refused.Add($"enemy {IdOf(entry)} ({entry.State.PrefabId}) has no native body");
				continue;
			}

			body.gameObject.AddComponent<SpawnReplayMarker>();
			ApplyBody(body, entry, bind);
		}

		// An incomplete restore cannot prove that an unbound native body is surplus.
		if (refused.Count == 0)
		{
			foreach (var index in plan.DestroyCopies)
			{
				discard(animals[index]);
			}
		}

		log.LogInformation("[EnemyRestore] {Reused} generated bodies reused, {Surplus} surplus, {Refused} saved rows without a native body.",
			plan.Pairs.Count, plan.DestroyCopies.Count, refused.Count);
		persistence.Complete(roster, refused);
	}

	internal static NetworkEntityId IdOf(EnemyRosterPersistence.RestoreEntry entry)
	{
		var id = entry.State.EntityId;
		return new NetworkEntityId(id.Epoch, id.Counter, id.Generation);
	}

	private static void ApplyBody(BuildingEntity body, EnemyRosterPersistence.RestoreEntry entry,
		Action<BuildingEntity, EnemyRosterPersistence.RestoreEntry> bind)
	{
		var placement = entry.Placement;
		body.transform.position = new Vector3(placement.Position.X, placement.Position.Y, body.transform.position.z);
		body.transform.rotation = Quaternion.Euler(0f, 0f, placement.Rotation);
		// The saved state has already resolved damage and drops. Restoring health is an absolute write.
		Health(body) = entry.State.Health;
		bind(body, entry);
	}
}
