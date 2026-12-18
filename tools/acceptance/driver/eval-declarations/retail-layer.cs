// eval declaration: retail-layer
// declares: AcceptanceRetailLayer
// serves: retail-layer-5, retail-layer-6, retail-layer-8, retail-layer-9, retail-layer-9-desolate
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using CasualtiesUnknownOnline.Runtime.Persistence;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using CasualtiesUnknownOnline.Runtime.Session.Persistence;
using HarmonyLib;
using UnityEngine;

public static class AcceptanceRetailLayer
{
	static Harmony hooks;
	static int finishes, depth, modifier, elders, expected, stalactites, unsafeCeilings, crystals, effects;
	static float start, before, after, earlyArmor, lateArmor, highest, limit, spawnY;
	static bool hidden, fogFlag, fogActive, moreFog;
	static string terrain, placedTerrain, fixtures, placement;
	static ElderThornbackBehaviour[] placedElders = new ElderThornbackBehaviour[0];
	static int elderStarts;
	static string savedItems, restoredItems, damageSource;
	static int generationDamage;
	static int dormantGround, earlySimulation;

	static string Ground()
	{
		var kernel = (ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(ItemKernelAuthority));
		var rows = new List<string>();
		foreach (var item in kernel.QueryItems().Values) {
			if (item.Location.Kind == CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.World)
				rows.Add(item.Identity.InstanceId.ToString(CultureInfo.InvariantCulture) + "/" + item.Identity.DefinitionId);
		}
		rows.Sort(StringComparer.Ordinal);
		return rows.Count + "/" + Hash(rows);
	}

	// Runtime drops can legitimately change while a client returns to the menu or rejoins.
	public static void Saved(WorldCutReport report)
	{
		if (report.Captured && report.Reason == WorldCutReason.MenuReturn) savedItems = Ground();
	}

	public static void Restored(bool __result) { if (__result) restoredItems = Ground(); }

	// A later census cannot see a loss that the host has already committed on both peers.
	public static void Landed()
	{
		var world = WorldGeneration.world;
		var kernel = (ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(ItemKernelAuthority));
		foreach (var row in kernel.QueryItems().Values) {
			Item item;
			if (row.Location.Kind != CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.World
				|| !CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(row.Identity.InstanceId, out item)
				|| item.transform.parent != null || world.GetClosestChunkRenderer(world.WorldToBlockPos(item.transform.position)).enabled) continue;
			dormantGround++;
			if (item.rb.simulated) earlySimulation++;
		}
	}

	public static void Damage(WorldGeneration __instance)
	{
		if (placement == null || finishes != 0 || !__instance.generatingWorld) return;
		generationDamage++;
		if (damageSource != null) return;
		var stack = new System.Diagnostics.StackTrace();
		foreach (var frame in stack.GetFrames()) {
			var method = frame.GetMethod();
			if (method.DeclaringType != null && method.DeclaringType.Assembly == typeof(WorldGeneration).Assembly && method.DeclaringType != typeof(WorldGeneration)) {
				damageSource = method.DeclaringType.Name + "." + method.Name;
				break;
			}
		}
	}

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
		fogFlag = fogActive = false;
		moreFog = WorldGeneration.GetRunSettingBool("cuomorefoglayers");
		foreach (var value in LayerModifier.availableModifiers) {
			if (value is FoggyModifier) { fogFlag = value.hideOnFirstLayer; fogActive = value.active; }
			else if (value.active) hidden |= value.hideOnFirstLayer;
			if (value.active) modifier = value.modifierIndex;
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
			else if ((depth == 2 || depth == 5) && entity.GetComponent<StalactiteDropper>() != null) {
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
			savedItems = restoredItems = damageSource = null;
			generationDamage = 0;
			dormantGround = earlySimulation = 0;
			placedElders = new ElderThornbackBehaviour[0];
			elderStarts = 0;
			if (hooks == null) {
				hooks = new Harmony("cuo.acceptance.retail-layer");
				var bridge = Type.GetType("CasualtiesUnknownOnline.GameAdapter.WorldGenPatchAdapter, CasualtiesUnknownOnline.GameAdapter", true);
				var move = AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(WorldGeneration), "WorldPlaceEntities"));
				hooks.Patch(move, postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Placement")));
				hooks.Patch(AccessTools.Method(typeof(WorldSaveService), "OnCutReported"), postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Saved")));
				hooks.Patch(AccessTools.Method(typeof(WorldSaveService), "TryContinue"), postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Restored")));
				var authority = Type.GetType("CasualtiesUnknownOnline.GameAdapter.WorldGen.GeneratedItemAuthority, CasualtiesUnknownOnline.GameAdapter", true);
				hooks.Patch(AccessTools.Method(authority, "ReconcileRestoredItems"), postfix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Landed")));
				var damage = AccessTools.Method(typeof(WorldGeneration), "DamageBlock", new Type[] { typeof(Vector2Int), typeof(float), typeof(bool), typeof(bool), typeof(bool) });
				hooks.Patch(damage, prefix: new HarmonyMethod(typeof(AcceptanceRetailLayer).GetMethod("Damage")));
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
			modifier, hidden, fogFlag, fogActive, moreFog, elders, expected, stalactites, unsafeCeilings, spawnY, highest, limit,
			crystals, effects, terrain, fixtures, placement, placedTerrain, retained, elderStarts, dynamicBodies,
			savedItems, restoredItems, dormantGround, earlySimulation, generationDamage, damageSource });
	}
}
