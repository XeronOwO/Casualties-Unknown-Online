// eval declaration: retail-crystals
// declares: AcceptanceRetailCrystals
// serves: retail-layer-8
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AcceptanceRetailCrystals
{
	static Harmony hooks;
	static Type recorder = AccessTools.TypeByName("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder");
	static List<Item> spawned = new List<Item>();
	static Vector2 point;
	static readonly Func<BuildingEntity, Vector2> Anchor = (Func<BuildingEntity, Vector2>)AccessTools.Method(
		AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.World.GeneratedBuildingMount"), "PositionOf").CreateDelegate(typeof(Func<BuildingEntity, Vector2>));
	static bool observing;
	static CultureInfo inv = CultureInfo.InvariantCulture;
	static string Key(Vector2 p) { return p.x.ToString("R", inv) + "," + p.y.ToString("R", inv); }
	static int Count(string clip, Vector2 at) { return (int)AccessTools.Method(recorder, "CountAt").Invoke(null, new object[] { clip, at }); }
	static CrystalEffect Fragile(CrystalBehaviour crystal) {
		var effects = (List<CrystalEffect>)AccessTools.Field(typeof(CrystalBehaviour), "effects").GetValue(crystal);
		if (effects != null) foreach (var effect in effects) if (effect.GetType().Name == "CrystalFragile") return effect;
		return null;
	}
	public static void ItemCreated(Item __instance) {
		if (observing && At(__instance.transform.position, point)) spawned.Add(__instance);
	}
	static bool At(Vector2 a, Vector2 b) { return a.x == b.x && a.y == b.y; }
	static string Choose(BuildingEntity[] all, string skip) {
		string best = null;
		var distance = float.MaxValue;
		var reward = -1;
		foreach (var entity in all) {
			var c = entity.GetComponent<CrystalBehaviour>();
			if (!entity.specialShatter || entity.health < 0.5f || !entity.gameObject.activeInHierarchy || c == null || Fragile(c) == null
				|| entity.GetComponent<RuntimeEntityCreation>() != null) continue;
			var effects = (List<CrystalEffect>)AccessTools.Field(typeof(CrystalBehaviour), "effects").GetValue(c);
			if (effects.Exists(e => e.GetType().Name == "CrystalHealing" || e.GetType().Name == "CrystalKinetic" || e.GetType().Name == "CrystalUnstable")) continue;
			Vector2 at = Anchor(entity);
			if (skip.Length > 0 && Vector2.Distance(at, Parse(skip)) < 10f) continue;
			var guaranteed = entity.alwaysDrop.Length + entity.guaranteedDropAmount;
			var potential = guaranteed > 0 ? 2 : (entity.itemsDropOnDestroy.Length > 0 ? 1 : 0);
			if (potential < reward) continue;
			var nearest = float.MaxValue;
			foreach (var neighbour in all) {
				if (neighbour == entity || neighbour.GetComponent<CrystalBehaviour>() == null) continue;
				nearest = Math.Min(nearest, Vector2.Distance(Anchor(neighbour), at));
			}
			if (nearest <= 0.001f || (potential == reward && nearest >= distance)) continue;
			best = Key(at);
			distance = nearest;
			reward = potential;
		}
		return JsonSerializer.Serialize(new { ok = best != null, target = best, distance, reward });
	}
	static Vector2 Parse(string key) {
		var parts = key.Split(',');
		return new Vector2(float.Parse(parts[0], inv), float.Parse(parts[1], inv));
	}
	public static string Run(string mode, string key, string wanted) {
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			observing = false;
			spawned.Clear();
			AccessTools.Method(recorder, "Stop").Invoke(null, null);
			return "{\"ok\":true}";
		}
		var all = Object.FindObjectsByType<BuildingEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		if (mode == "choose") return Choose(all, key);
		var target = Parse(key);
		if (mode == "arm" || mode == "restore") point = target;
		var neighbours = new List<string>();
		var live = 0;
		CrystalEffect fragile = null;
		var prefab = "";
		var guaranteed = 0;
		foreach (var entity in all) {
			if (!entity.specialShatter || entity.health < 0.5f) continue;
			Vector2 at = Anchor(entity);
			if (At(at, target)) {
				if (mode == "arm") {
					entity.transform.position += Vector3.right * (wanted == "left" ? -0.25f : 0.25f);
					point = entity.transform.position;
				}
				live++;
				prefab = entity.id;
				guaranteed = entity.alwaysDrop.Length + entity.guaranteedDropAmount;
				var crystal = entity.GetComponent<CrystalBehaviour>();
				if (crystal != null) fragile = Fragile(crystal);
			} else if ((at - target).sqrMagnitude <= 36f) neighbours.Add(entity.id + "/" + Key(at));
		}
		neighbours.Sort(StringComparer.Ordinal);
		if (mode == "arm") {
			if (hooks == null) {
				hooks = new Harmony("cuo.acceptance.retail-crystals");
				hooks.Patch(AccessTools.Method(typeof(Item), "Awake"), postfix: new HarmonyMethod(typeof(AcceptanceRetailCrystals).GetMethod("ItemCreated")));
			}
			spawned.Clear();
			AccessTools.Method(recorder, "Start").Invoke(null, null);
		}
		if (mode == "touch") {
			if (live != 1 || fragile == null) return "{\"ok\":false,\"error\":\"missing-fragile\"}";
			observing = true;
			try { fragile.Touched(PlayerCamera.main.body.gameObject); } finally { observing = false; }
		}
		var ids = new List<string>();
		if (mode != "restore") foreach (var item in spawned) {
			if (item == null) continue;
			var marker = item.GetComponent<ItemInstanceId>();
			if (marker != null && marker.Id != 0) ids.Add(marker.Id.ToString(inv) + "/" + item.id);
		}
		ids.Sort(StringComparer.Ordinal);
		var matched = 0;
		if (mode != "arm" && wanted.Length > 0) foreach (var pair in wanted.Split('|')) {
			var parts = pair.Split('/');
			Item item;
			if (ItemInstanceId.TryFindItem(ulong.Parse(parts[0], inv), out item) && item.id == parts[1]) matched++;
		}
		var kernel = (ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(ItemKernelAuthority));
		var consumed = 0;
		var exact = 0;
		foreach (var row in kernel.QueryWorldEntities().Consumptions) {
			if (row.Kind != (int)EntityEventKind.CrystalFragileBroken || row.Position.X != Mathf.FloorToInt(target.x) || row.Position.Y != Mathf.FloorToInt(target.y)) continue;
			consumed++;
			if (row.Position.Placement.HasValue && row.Position.Placement.Value.Item1 == target.x && row.Position.Placement.Value.Item2 == target.y) exact++;
		}
		return JsonSerializer.Serialize(new { ok = true, key, prefab, live, fragile = fragile != null, guaranteed, consumed, exact,
			neighbours = string.Join("|", neighbours), spawned = spawned.Count, ids = string.Join("|", ids), matched,
			at = Key(point), glass = Count("glass", point), shatter = Count("crystalshatter", point) });
	}
}
