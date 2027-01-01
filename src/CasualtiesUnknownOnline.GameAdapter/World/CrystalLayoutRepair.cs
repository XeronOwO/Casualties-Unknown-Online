using System.Collections.Generic;
using System.Linq;
using CasualtiesUnknownOnline.GameState.Domains.WorldEntities;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Protocol.Messages;
using CasualtiesUnknownOnline.Runtime.Session.World;
using Microsoft.Extensions.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CasualtiesUnknownOnline.GameAdapter.World;

/// <summary>One physical crystal may supply several event rows. Repair the whole mount before the next native touch.</summary>
internal static class CrystalLayoutRepair
{
	private readonly record struct Site(string Prefab, float X, float Y)
	{
		internal static Site Of(TrapLayoutEntryMsg row) => new(row.PrefabName, row.X, row.Y);
	}

	internal static void Apply(IReadOnlyList<TrapLayoutEntryMsg> host, IReadOnlyList<TrapEntityScan.Scanned> local,
		TrapLayoutAlignment changes, WorldEntityState? facts, ILogger<TrapLayoutApplication> log)
	{
		var affected = new HashSet<Site>();
		foreach (var row in changes.ToSpawn.Where(row => EntityEventProfiles.IsCrystal(row.Kind)))
		{
			affected.Add(Site.Of(row));
		}
		foreach (var index in changes.ToDestroy)
		{
			if (local[index].Component is CrystalBehaviour)
			{
				affected.Add(Site.Of(local[index].Entry));
			}
		}
		var expected = host.Where(row => EntityEventProfiles.IsCrystal(row.Kind)).ToLookup(Site.Of);
		var existing = new Dictionary<Site, List<BuildingEntity>>();
		var names = new HashSet<string>(affected.Select(site => site.Prefab));
		// A stock crystal without effects can lose its behaviour while retaining its body.
		// Also find shells with a missing effects list, which contribute no scan rows.
		foreach (var building in Object.FindObjectsByType<BuildingEntity>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
		{
			var prefab = TrapEntityScan.PrefabNameOf(building.gameObject);
			if (!names.Contains(prefab) || building.health < 0.5f)
			{
				continue;
			}
			var point = GeneratedBuildingMount.PositionOf(building);
			var site = new Site(prefab, point.x, point.y);
			if (!affected.Contains(site))
			{
				continue;
			}
			if (!existing.TryGetValue(site, out var copies))
			{
				existing.Add(site, copies = []);
			}
			copies.Add(building);
		}

		using var snapshot = CallContext.Enter(CallContext.Origin.WorldSnapshot);
		var random = Random.state;
		try
		{
			foreach (var site in affected)
			{
				Repair(site, [.. expected[site]], existing.TryGetValue(site, out var copies) ? copies : [], facts, log);
			}
		}
		finally
		{
			Random.state = random;
		}
	}

	private static void Repair(Site site, List<TrapLayoutEntryMsg> rows, List<BuildingEntity> copies, WorldEntityState? facts, ILogger<TrapLayoutApplication> log)
	{
		if (rows.Count == 0)
		{
			foreach (var copy in copies)
			{
				if (copy.TryGetComponent<CrystalBehaviour>(out var surplus))
				{
					Object.Destroy(surplus.gameObject);
				}
			}
			return;
		}

		var prefab = Resources.Load<GameObject>(site.Prefab);
		if (prefab == null || !prefab.TryGetComponent<CrystalBehaviour>(out _) || !prefab.TryGetComponent<BuildingEntity>(out var model))
		{
			log.LogWarning("[TrapLayout] unexpected crystal prefab {Prefab} at ({X},{Y}).", site.Prefab, site.X, site.Y);
			return;
		}
		if (TrapStateProfiles.CrystalDestroyed(facts, site.X, site.Y, model.id))
		{
			foreach (var copy in copies)
			{
				Object.Destroy(copy.gameObject);
			}
			return;
		}

		var names = rows.Select(row => TrapEntityScan.EffectOf(row.Kind)).OfType<string>().Distinct().ToArray();
		var best = -1;
		CrystalBehaviour? crystal = null;
		foreach (var copy in copies)
		{
			if (!copy.TryGetComponent<CrystalBehaviour>(out var candidate) || candidate.build == null)
			{
				continue;
			}
			var active = CrystalEffectAccess.EffectTypeNames(candidate);
			if (active.Any(name => TrapEntityScan.KindsOfEffect(name).Length > 0 && !names.Contains(name)))
			{
				continue;
			}
			var matched = names.Count(active.Contains);
			if (matched > best)
			{
				best = matched;
				crystal = candidate;
			}
		}
		var created = crystal == null;
		if (crystal == null)
		{
			var go = Object.Instantiate(prefab, new Vector3(site.X, site.Y), prefab.transform.rotation);
			go.AddComponent<SpawnReplayMarker>();
			crystal = go.GetComponent<CrystalBehaviour>();
			GeneratedBuildingMount.BindCrystal(crystal);
		}
		if (!CrystalEffectAccess.Restore(crystal, names))
		{
			if (created)
			{
				Object.Destroy(crystal.gameObject);
			}
			log.LogWarning("[TrapLayout] cannot initialize crystal effects at ({X},{Y}).", site.X, site.Y);
			return;
		}
		foreach (var copy in copies)
		{
			if (copy != crystal.build)
			{
				Object.Destroy(copy.gameObject);
			}
		}
		if (rows.FirstOrDefault(row => row.CreationKey is not null)?.CreationKey is { } key)
		{
			RuntimeEntityCreation.Stamp(crystal.build, RuntimeEntityKey.FromKeyMsg(key));
		}
		foreach (var row in rows)
		{
			switch (TrapStateProfiles.SpentAt(facts, row.Kind, site.X, site.Y))
			{
				case EntityEventKind.CrystalMimicTriggered:
					CrystalStateActions.ApplyCrystalMimic(crystal, playSound: false);
					break;
				case EntityEventKind.CrystalEMPActivated:
					CrystalStateActions.ApplyCrystalEMP(crystal);
					break;
				case EntityEventKind.CrystalHealingUsed:
				case EntityEventKind.CrystalShySwapped:
					FirstContactSync.Restore(new EntityEventMsg
					{
						Kind = row.Kind,
						Position = new NetVector2Msg(site.X, site.Y),
						Exchange = facts?.Consumptions.FirstOrDefault(c => c.Kind == (int)row.Kind && c.Position.Placement == (site.X, site.Y))?.Exchange,
					});
					break;
			}
		}
		log.LogInformation("[TrapLayout] restored {Prefab} at ({X},{Y}) with {Count} crystal effects.", site.Prefab, site.X, site.Y, names.Length);
	}
}
