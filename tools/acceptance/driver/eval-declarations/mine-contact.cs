// eval declaration: mine-contact
// declares: AcceptanceMineContact
// serves: mine-blast
using System;
using System.Text.Json;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using CasualtiesUnknownOnline.Runtime.Session.Items;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AcceptanceMineContact
{
	static Harmony hooks;
	static Vector2 point;
	static GameObject contact;
	static BuildingEntity mine, crate;
	static string mineKey, crateKey;
	static int presses, results, native, replay, collisions;
	static bool pressedSprite;
	static Type recorder = AccessTools.TypeByName("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder");

	static bool At(Vector2 a, Vector2 b) { return (a - b).sqrMagnitude < 0.001f; }
	static int Count(string clip, Vector2 pos) {
		return (int)AccessTools.Method(recorder, "CountAt").Invoke(null, new object[] { clip, pos });
	}
	static string Key(BuildingEntity entity) {
		if (entity == null) return null;
		var stamp = entity.GetComponent<RuntimeEntityCreation>();
		if (stamp == null || stamp.CreationSequence == 0) return null;
		return stamp.Id + "/" + stamp.CellX + "/" + stamp.CellY + "/" + stamp.CreatorSteamId + "/" + stamp.CreationSequence;
	}

	public static void Start(BuildingEntity __instance) {
		Vector2 p = __instance.transform.position;
		if (At(p, point) && __instance.GetComponent<MineScript>() != null) mine = __instance;
		else if (At(p, point + 3f * Vector2.right) && __instance.id == "containercrate") crate = __instance;
		else return;
		// Only the two fixtures are fixed. The original colliders and damage handlers stay live.
		__instance.requireGround = false;
		__instance.ignoreBodyOptimize = true;
		var rb = __instance.GetComponent<Rigidbody2D>();
		if (rb != null) rb.bodyType = RigidbodyType2D.Kinematic;
		if (__instance == crate) __instance.health = 1f;
	}
	public static void Tick() {
		if (mine == null) return;
		var script = mine.GetComponent<MineScript>();
		if (script.pressedSprite != null && mine.GetComponent<SpriteRenderer>().sprite == script.pressedSprite) pressedSprite = true;
	}
	public static void Collision(MineScript __instance, Collision2D collision) {
		if (contact != null && __instance.build == mine && collision.collider.gameObject == contact) collisions++;
	}
	public static void Event(EntityEventKind kind, Vector2 position) {
		if (!At(position, point)) return;
		if (kind == EntityEventKind.MinePressed) presses++;
		if (kind == EntityEventKind.MineExploded) results++;
	}
	public static void Native(ExplosionParams param) { if (At(param.position, point + Vector2.up)) native++; }
	public static void Replay(ExplosionParams param) { if (At(param.position, point + Vector2.up)) replay++; }
	static void Watch(Type type, string name, string probe) {
		hooks.Patch(AccessTools.Method(type, name), prefix: new HarmonyMethod(typeof(AcceptanceMineContact).GetMethod(probe)));
	}

	public static string Run(string mode, float x, float y) {
		if (mode == "stop" || mode == "arm") {
			if (contact != null) Object.Destroy(contact);
			mine = crate = null;
			mineKey = crateKey = null;
			presses = results = native = replay = collisions = 0;
			pressedSprite = false;
		}
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			AccessTools.Method(recorder, "Stop").Invoke(null, null);
			return "{\"ok\":true}";
		}
		if (mode == "choose") {
			Vector2 origin = PlayerCamera.main.body.transform.position;
			var world = WorldGeneration.world;
			for (int radius = 36; radius >= 16; radius -= 2) {
				for (int i = 0; i < 72; i++) {
					var angle = (i % 2 == 0 ? i : -i) * Mathf.PI / 72f;
					var offset = new Vector2(Mathf.Sign(x) * Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
					var p = new Vector2(Mathf.Floor(origin.x + offset.x) + 0.5f, Mathf.Floor(origin.y + offset.y) + 0.5f);
					if (Mathf.Abs(p.x) > world.halfWidth - 14 || Mathf.Abs(p.y) > world.halfHeight - 14 || (point - p).sqrMagnitude < 225f) continue;
					if (Physics2D.OverlapCircle(p, 1.1f) != null || Physics2D.OverlapCircle(p + 3f * Vector2.right, 1.1f) != null) continue;
					if (world.GetBlock(world.WorldToBlockPos(p)) != 0 || world.GetBlock(world.WorldToBlockPos(p + 3f * Vector2.right)) != 0) continue;
					return JsonSerializer.Serialize(new { ok = true, x = p.x, y = p.y });
				}
			}
			return "{\"ok\":false,\"error\":\"no-clear-space\"}";
		}
		if (mode == "arm") {
			point = new Vector2(x, y);
			if (hooks == null) {
				hooks = new Harmony("cuo.acceptance.mine-contact");
				Watch(typeof(BuildingEntity), "Start", "Start");
				Watch(typeof(WorldGeneration), "Update", "Tick");
				Watch(typeof(MineScript), "OnCollisionEnter2D", "Collision");
				Watch(typeof(WorldGeneration), "CreateExplosion", "Native");
				Watch(typeof(RuntimeEntityCreation).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.TrapVisualReplay", true), "ReplayExplosion", "Replay");
				Watch(typeof(RuntimeEntityCreation).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.EntityEventSync", true), "OnTrapTriggered", "Event");
			}
			AccessTools.Method(recorder, "Start").Invoke(null, null);
		}
		if (mode == "stage") {
			Utils.Create("landmine", point, 0f);
			Utils.Create("containercrate", point + 3f * Vector2.right, 0f);
		}
		if (mode == "touch") {
			if (mine == null || crate == null) return "{\"ok\":false,\"error\":\"fixture-gone\"}";
			var collider = mine.GetComponent<Collider2D>();
			contact = new GameObject("CUO.Acceptance.Contact");
			contact.layer = PlayerCamera.main.body.limbs[11].gameObject.layer;
			contact.transform.position = collider.bounds.center;
			contact.AddComponent<Rigidbody2D>().gravityScale = 0f;
			contact.AddComponent<CircleCollider2D>().radius = 0.25f;
			Physics2D.SyncTransforms();
		}
		if (mine != null) mineKey = Key(mine);
		if (crate != null) crateKey = Key(crate);
		var committed = 0;
		var kernel = (ItemKernelAuthority)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(ItemKernelAuthority));
		foreach (var row in kernel.QueryWorldEntities().Consumptions) {
			if (row.Kind == (int)EntityEventKind.MineExploded && row.Position.X == Mathf.FloorToInt(point.x) && row.Position.Y == Mathf.FloorToInt(point.y)) committed++;
		}
		return JsonSerializer.Serialize(new { ok = true, mineKey, crateKey, mineLive = mine != null, crateLive = crate != null,
			presses, results, native, replay, committed, collisions, pressedSprite, pressSounds = Count("mine", point),
			resultSounds = Count("explosion", Vector2.zero), distance = Vector2.Distance(point, PlayerCamera.main.body.transform.position) });
	}
}
