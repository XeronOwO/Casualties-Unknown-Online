// eval declaration: jumppad-object
// declares: AcceptancePadContact
// serves: jumppad-object
using System;
using System.Text.Json;
using CasualtiesUnknownOnline.GameAdapter.Items;
using CasualtiesUnknownOnline.GameAdapter.World;
using CasualtiesUnknownOnline.Runtime.Protocol;
using HarmonyLib;
using UnityEngine;

public static class AcceptancePadContact
{
	static Harmony hooks;
	static JumpPadScript pad;
	static Item item;
	static int launched, shakes, collisions;
	static Type recorder = Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance", true);

	public static void Shake(float amount) { if (amount == 70f) shakes++; }
	public static void Trigger(EntityEventKind kind, Vector2 position) {
		if (kind == EntityEventKind.JumpPadLaunched && pad != null && Vector2.Distance(position, pad.transform.position) < 0.01f) launched++;
	}
	public static void Collision(JumpPadScript __instance, Collision2D collision, bool __runOriginal) {
		if (__runOriginal && __instance == pad && collision.gameObject.GetComponent<Item>() != null) collisions++;
	}
	public static string Run(string mode, string key, string id) {
		if (mode == "stop") {
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			item = null;
			pad = null;
			AccessTools.Method(recorder, "Stop").Invoke(null, null);
			return "{\"ok\":true}";
		}
		if (mode == "arm") {
			foreach (var stamp in UnityEngine.Object.FindObjectsOfType<RuntimeEntityCreation>()) {
				if (key == stamp.Id + "/" + stamp.CreatorSteamId + "/" + stamp.CreationSequence) pad = stamp.GetComponent<JumpPadScript>();
			}
			if (pad == null) return "{\"ok\":false,\"error\":\"no-pad\"}";
			launched = shakes = collisions = 0;
			hooks = new Harmony("cuo.acceptance.pad-object");
			var type = typeof(AcceptancePadContact);
			hooks.Patch(AccessTools.Method(typeof(Shaker), "Shake"), prefix: new HarmonyMethod(type.GetMethod("Shake")));
			hooks.Patch(AccessTools.Method(typeof(JumpPadScript), "OnCollisionEnter2D"), postfix: new HarmonyMethod(type.GetMethod("Collision")));
			var sync = typeof(RuntimeEntityCreation).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.EntityEventSync", true);
			hooks.Patch(AccessTools.Method(sync, "OnTrapTriggered"), prefix: new HarmonyMethod(type.GetMethod("Trigger")));
			AccessTools.Method(recorder, "Start").Invoke(null, null);
		}
		var box = pad.GetComponent<BoxCollider2D>().bounds;
		if (mode == "drop") {
			item = Utils.Create("bandage", new Vector2(box.center.x, box.max.y + 0.7f), 0f).GetComponent<Item>();
			item.rb.velocity = Vector2.down;
			item.rb.WakeUp();
			Physics2D.SyncTransforms();
		}
		if (item == null && id.Length != 0) {
			foreach (var candidate in Item.allItems) {
				if (candidate == null || candidate.id != "bandage") continue;
				var stamp = candidate.GetComponent<ItemInstanceId>();
				if (stamp != null && stamp.Id.ToString() == id) { item = candidate; break; }
			}
		}
		var tag = item == null ? null : item.GetComponent<ItemInstanceId>();
		var cooldown = (float)AccessTools.Field(typeof(JumpPadScript), "cooldown").GetValue(pad);
		var plays = (int)AccessTools.Method(recorder, "CountAt").Invoke(null, new object[] { "jumppad", (Vector2)pad.transform.position });
		return JsonSerializer.Serialize(new { ok = true, launched, shakes, collisions, plays, cooldown,
			identity = tag == null ? "" : tag.Id.ToString(), height = item == null ? 0f : item.transform.position.y - box.max.y });
	}
}
