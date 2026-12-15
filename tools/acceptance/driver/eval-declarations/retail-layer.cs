// eval declaration: retail-layer
// declares: AcceptanceRetailLayer
// serves: retail-layer-5, retail-layer-6, retail-layer-8
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using HarmonyLib;
using UnityEngine;

public static class AcceptanceRetailLayer
{
	static Harmony hooks;
	static int finishes, depth, modifier, elders, expected, stalactites, unsafeCeilings, crystals, effects;
	static float start, before, after, earlyArmor, lateArmor, highest, limit, spawnY;
	static bool hidden, fogExcluded;
	static string terrain, placedTerrain, fixtures, placement;
	static ElderThornbackBehaviour[] placedElders = new ElderThornbackBehaviour[0];
	static int elderStarts;

	static string Hash(IEnumerable<string> rows)
	{
		var hash = 14695981039346656037UL;
		foreach (var ch in string.Join(";", rows)) hash = unchecked((hash ^ ch) * 1099511628211UL);
		return hash.ToString("X16");
	}

	public static void Placement(bool __result)
	{
		if (__result) return;
		var isolation = Type.GetType("CasualtiesUnknownOnline.GameAdapter.WorldGen.WorldGenRandomIsolation, CasualtiesUnknownOnline.GameAdapter", true);
		placement = (string)AccessTools.Method(isolation, "StateHex").Invoke(null, null);
		placedTerrain = Terrain();
		placedElders = UnityEngine.Object.FindObjectsByType<ElderThornbackBehaviour>(FindObjectsSortMode.None);
	}

	public static void ElderStarted() { elderStarts++; }

	static string Terrain()
	{
		var hash = 14695981039346656037UL;
		foreach (var tile in (ushort[,])AccessTools.Field(typeof(WorldGeneration), "worldBlocks").GetValue(WorldGeneration.world))
			hash = unchecked((hash ^ tile) * 1099511628211UL);
		return hash.ToString("X16");
	}

	public static void Finish()
	{
		var world = WorldGeneration.world;
		var body = PlayerCamera.main.body;
		depth = world.biomeDepth;
		finishes++;
		start = before = world.timeSinceFinishedGeneration;
		after = -1f;
		earlyArmor = body.limbs[0].GetArmorReduction();
		lateArmor = 0f;
		modifier = -1;
		hidden = false;
		fogExcluded = false;
		foreach (var value in LayerModifier.availableModifiers) {
			if (value is FoggyModifier) fogExcluded = value.hideOnFirstLayer && !value.active;
			if (value.active) { modifier = value.modifierIndex; hidden |= value.hideOnFirstLayer; }
		}
		terrain = Terrain();
		var heights = Type.GetType("CasualtiesUnknownOnline.Acceptance.SpawnRecorder, CasualtiesUnknownOnline.Acceptance", true);
		var height = AccessTools.Method(heights, "SpawnY").Invoke(null, new object[] { body });
		spawnY = height is float ? (float)height : -10000f;
		// Native places the pivot 1.5 below a hit at least 5 below the applicable upper bound.
		limit = (depth == 5 ? world.halfHeight : spawnY) - 6.5f;
		highest = -10000f;
		elders = stalactites = unsafeCeilings = crystals = effects = 0;
		expected = Mathf.RoundToInt(WorldGeneration.GetRunSettingFloat("eldercount"));
		var rows = new List<string>();
		var field = AccessTools.Field(typeof(CrystalBehaviour), "effects");
		foreach (var entity in UnityEngine.Object.FindObjectsByType<BuildingEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
			var at = entity.transform.position;
			var kind = entity.id;
			if (entity.GetComponent<ElderThornbackBehaviour>() != null) elders++;
			else if (entity.GetComponent<StalactiteDropper>() != null) {
				stalactites++;
				highest = Math.Max(highest, at.y);
				if (at.y > limit + 0.001f) unsafeCeilings++;
			} else if (entity.specialShatter) {
				crystals++;
				var crystal = entity.GetComponent<CrystalBehaviour>();
				if (crystal != null) {
					foreach (var effect in (List<CrystalEffect>)field.GetValue(crystal)) {
						kind += "/" + effect.GetType().Name;
						effects++;
					}
				}
			} else continue;
			rows.Add(kind + ":" + at.x.ToString("R", CultureInfo.InvariantCulture) + "," + at.y.ToString("R", CultureInfo.InvariantCulture));
		}
		rows.Sort(StringComparer.Ordinal);
		fixtures = Hash(rows);
	}

	// Observe the native clock boundary on the local client even when the other client is still loading.
	public static void Tick(WorldGeneration __instance)
	{
		if (finishes == 0 || after >= 0 || __instance.generatingWorld || __instance.biomeDepth != depth) return;
		var elapsed = __instance.timeSinceFinishedGeneration;
		if (elapsed < 5f) { before = elapsed; return; }
		after = elapsed;
		lateArmor = PlayerCamera.main.body.limbs[0].GetArmorReduction();
	}

	public static string Run(string mode)
	{
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			placedElders = new ElderThornbackBehaviour[0];
			return "{\"ok\":true}";
		}
		if (mode == "arm") {
			finishes = 0;
			depth = -1;
			after = -1f;
			placement = null;
			placedTerrain = null;
			placedElders = new ElderThornbackBehaviour[0];
			elderStarts = 0;
			if (hooks == null) {
				hooks = new Harmony("cuo.acceptance.retail-layer");
				var bridge = Type.GetType("CasualtiesUnknownOnline.GameAdapter.WorldGenPatchAdapter, CasualtiesUnknownOnline.GameAdapter", true);
				var move = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(WorldGeneration), "WorldPlaceEntities"));
				hooks.Patch(move, postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Placement")));
				hooks.Patch(AccessTools.Method(typeof(ElderThornbackBehaviour), "Start"), postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("ElderStarted")));
				hooks.Patch(AccessTools.Method(bridge, "OnWorldGenerated"), postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Finish")));
				hooks.Patch(AccessTools.Method(typeof(WorldGeneration), "Update"), postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Tick")));
			}
		}
		var retained = 0;
		var dynamicBodies = 0;
		foreach (var elder in placedElders) {
			if (elder == null || !elder.gameObject.activeInHierarchy) continue;
			retained++;
			if (elder.GetComponent<Rigidbody2D>().bodyType == RigidbodyType2D.Dynamic) dynamicBodies++;
		}
		return JsonSerializer.Serialize(new { ok = true, finishes, depth, start, before, after, earlyArmor, lateArmor,
			modifier, hidden, fogExcluded, elders, expected, stalactites, unsafeCeilings, spawnY, highest, limit,
			crystals, effects, terrain, fixtures, placement, placedTerrain, retained, elderStarts, dynamicBodies });
	}
}
