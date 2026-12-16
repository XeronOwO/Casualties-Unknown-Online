// eval declaration: sawblade-contact
// declares: AcceptanceSawblade
// serves: sawblade-contact
using System;
using System.Text.Json;
using CasualtiesUnknownOnline.GameAdapter.World;
using HarmonyLib;
using UnityEngine;

public static class AcceptanceSawblade
{
	static Harmony hooks;
	static Vector2 point;
	static BuildingEntity blade, animal;
	static string bladeKey, animalKey;
	static int contacts, entries, stays, ticks, deaths, decreases;
	static bool hold;
	static float previous;
	static readonly System.Collections.Generic.List<float> healthSteps = new System.Collections.Generic.List<float>();
	static Type recorder = AccessTools.TypeByName("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder");
	static string RosterId() {
		if (animal == null) return null;
		var adapter = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
		var domains = AccessTools.Field(adapter.GetType(), "_domains").GetValue(adapter);
		var sync = AccessTools.Field(domains.GetType(), "EnemySync").GetValue(domains);
		var args = new object[] { animal, null };
		return (bool)AccessTools.Method(sync.GetType(), "TryGetHostEnemyId").Invoke(sync, args) ? args[1].ToString() : null;
	}
	static void ReportDisplacedHit() {
		// The remote copy is four units behind. Its reported point is occupied by the blade on the host.
		var original = animal.transform.position;
		try {
			animal.transform.position = blade.GetComponent<Collider2D>().bounds.center;
			var bridge = AccessTools.Property(typeof(RuntimeEntityCreation).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge", true), "Impl").GetValue(null);
			animal.health -= 7f;
			AccessTools.Method(bridge.GetType(), "OnBuildingEntityDamaged").Invoke(bridge,
				new object[] { animal, 7f, false, true, CasualtiesUnknownOnline.Runtime.Protocol.Messages.SawContact.None });
		} finally { animal.transform.position = original; }
	}
	static Vector2 Seat() { return point + 4f * Vector2.right; }
	static string Key(BuildingEntity e) {
		var stamp = e.GetComponent<RuntimeEntityCreation>();
		if (stamp == null || stamp.CreationSequence == 0) return null;
		return stamp.Id + "/" + stamp.CreatorSteamId + "/" + stamp.CreationSequence;
	}
	public static void Start(BuildingEntity __instance) {
		Vector2 p = __instance.transform.position;
		if ((p - point).sqrMagnitude < 0.01f && __instance.GetComponent<SawbladeScript>() != null) blade = __instance;
		else if ((p - Seat()).sqrMagnitude < 0.01f && __instance.id == "shadecrawler") animal = __instance;
		else return;
		__instance.ignoreBodyOptimize = true;
		__instance.requireGround = false;
		var rb = __instance.GetComponent<Rigidbody2D>();
		if (rb == null) rb = __instance.gameObject.AddComponent<Rigidbody2D>();
		rb.gravityScale = 0f;
		rb.bodyType = RigidbodyType2D.Static;
		if (__instance == animal) {
			__instance.health = previous = 120f;
			healthSteps.Clear();
			healthSteps.Add(previous);
			__instance.GetComponent<SpiderHandler>().stunTime = 1000f;
		}
	}
	public static void Damage(BuildingEntity __instance) {
		if (__instance != animal) return;
		if (__instance.health != previous) healthSteps.Add(__instance.health);
		if (__instance.health < previous) decreases++;
		previous = __instance.health;
	}
	public static void Death(SpiderHandler __instance) {
		if (animal != null && __instance.gameObject == animal.gameObject) deaths++;
	}
	static void ResetPosition() {
		var rb = blade.GetComponent<Rigidbody2D>();
		rb.bodyType = RigidbodyType2D.Static;
		rb.position = point;
		blade.transform.position = point;
	}
	public static void Enter(SawbladeScript __instance, Collision2D collision, bool __runOriginal) {
		if (blade == null || animal == null || __instance.gameObject != blade.gameObject || collision.gameObject != animal.gameObject) return;
		contacts++;
		if (__runOriginal) entries++;
		if (!hold) ResetPosition();
	}
	public static void Stay(SawbladeScript __instance, Collision2D collision, bool __runOriginal) {
		if (blade == null || animal == null || __instance.gameObject != blade.gameObject || collision.gameObject != animal.gameObject) return;
		stays++;
		if (__runOriginal) ticks++;
		if (hold) ResetPosition();
	}
	static void Watch(Type type, string name, string probe, bool post) {
		var callback = new HarmonyMethod(typeof(AcceptanceSawblade).GetMethod(probe));
		hooks.Patch(AccessTools.Method(type, name), prefix: post ? null : callback, postfix: post ? callback : null);
	}
	public static string Run(string mode, float x, float y) {
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			blade = animal = null;
			AccessTools.Method(recorder, "Stop").Invoke(null, null);
			return "{\"ok\":true}";
		}
		if (mode == "choose") {
			Vector2 origin = PlayerCamera.main.body.transform.position;
			var world = WorldGeneration.world;
			for (int radius = 16; radius < 39; radius += 2) {
				for (int i = 0; i < 72; i++) {
					var angle = i * Mathf.PI / 36f;
					var p = origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
					if (Mathf.Abs(p.x) > world.halfWidth - 14 || Mathf.Abs(p.y) > world.halfHeight - 14) continue;
					if (Physics2D.OverlapCircle(p, 2f) != null || Physics2D.OverlapCircle(p + 4f * Vector2.right, 2f) != null) continue;
					if (world.GetBlock(world.WorldToBlockPos(p)) != 0 || world.GetBlock(world.WorldToBlockPos(p + 4f * Vector2.right)) != 0) continue;
					return JsonSerializer.Serialize(new { ok = true, x = p.x, y = p.y });
				}
			}
			return "{\"ok\":false,\"error\":\"no-clear-space\"}";
		}
		if (mode == "arm") {
			point = new Vector2(x, y);
			contacts = entries = stays = ticks = deaths = decreases = 0;
			previous = 0f;
			bladeKey = animalKey = null;
			hooks = new Harmony("cuo.acceptance.sawblade-contact");
			Watch(typeof(BuildingEntity), "Start", "Start", false);
			Watch(typeof(BuildingEntity), "CheckDamage", "Damage", false);
			Watch(typeof(SpiderHandler), "AnimalDeath", "Death", false);
			Watch(typeof(SawbladeScript), "OnCollisionEnter2D", "Enter", true);
			Watch(typeof(SawbladeScript), "OnCollisionStay2D", "Stay", true);
			AccessTools.Method(recorder, "Start").Invoke(null, null);
		}
		if (mode == "stage") {
			Utils.Create("sawblade", point, 0f);
			Utils.Create("shadecrawler", Seat(), 0f);
		}
		if (mode == "offset-hit") ReportDisplacedHit();
		if (mode == "touch" || mode == "hold") {
			hold = mode == "hold";
			var rb = blade.GetComponent<Rigidbody2D>();
			rb.bodyType = RigidbodyType2D.Dynamic;
			rb.constraints = RigidbodyConstraints2D.FreezeAll;
			var c = animal.GetComponent<Collider2D>();
			var s = blade.GetComponent<Collider2D>();
			blade.transform.position += c.bounds.center - s.bounds.center + Vector3.right * 0.25f;
			Physics2D.SyncTransforms();
			rb.WakeUp();
		}
		if (blade != null) bladeKey = Key(blade);
		if (animal != null) animalKey = Key(animal);
		return JsonSerializer.Serialize(new { ok = true, bladeKey, animalKey, rosterId = RosterId(), bladeId = blade == null ? null : blade.id,
			wear = blade == null ? -1f : blade.health, health = animal == null ? -1f : animal.health,
			contacts, entries, stays, ticks, deaths, decreases, healthSteps, sounds = ((System.Collections.IList)AccessTools.Method(recorder, "Since").Invoke(null, new object[] { "Saw" })).Count });
	}
}
