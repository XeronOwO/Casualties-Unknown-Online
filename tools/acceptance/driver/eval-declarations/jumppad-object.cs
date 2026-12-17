// eval declaration: jumppad-object
// declares: AcceptancePadContact
// serves: jumppad-object, jumppad-contact
using System;
using System.Collections;
using System.Collections.Generic;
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
	static readonly Dictionary<Item, float> peaks = new Dictionary<Item, float>();
	static Coroutine flight;
	static int launched, shakes, callbacks, readyContacts, impulses, limbLaunches;
	static float minLaunchVelocity;
	static Type recorder = Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance", true);

	// A bandage can hit the ceiling and land before the guest learns which id to read.
	static IEnumerator WatchFlight(float top) {
		var end = new WaitForEndOfFrame();
		while (pad != null) {
			yield return end;
			foreach (var candidate in Item.allItems) {
				if (candidate == null || candidate.id != "bandage" || (item != null && candidate != item)) continue;
				float peak;
				peaks.TryGetValue(candidate, out peak);
				peaks[candidate] = Mathf.Max(peak, candidate.transform.position.y - top);
			}
		}
	}

	public static void Shake(float amount) { if (amount == 70f) shakes++; }
	public static void Trigger(EntityEventKind kind, Vector2 position) {
		if (kind == EntityEventKind.JumpPadLaunched && pad != null && Vector2.Distance(position, pad.transform.position) < 0.01f) launched++;
	}
	public static void BeforeCollision(JumpPadScript __instance, Collision2D collision, float ___cooldown, out bool __state) {
		__state = __instance == pad && !__instance.disabled && ___cooldown <= 0f && collision.rigidbody && !collision.rigidbody.isKinematic;
	}
	public static void Collision(JumpPadScript __instance, Collision2D collision, bool __runOriginal, bool __state, float ___cooldown) {
		if (!__runOriginal || __instance != pad) return;
		if (collision.gameObject.GetComponent<Item>() != null) {
			callbacks++;
			if (__state) readyContacts++;
			if (__state && ___cooldown > 0f) impulses++;
		}
		var limb = collision.gameObject.GetComponent<Limb>();
		if (!__state || ___cooldown <= 0f || limb == null) return;
		// Read the native impulse before another physics step can put the body into the ceiling.
		limbLaunches++;
		minLaunchVelocity = float.MaxValue;
		foreach (var part in limb.body.limbs) minLaunchVelocity = Mathf.Min(minLaunchVelocity, part.rb.velocity.y);
	}
	public static string Run(string mode, string key, string id) {
		if (mode == "stop") {
			if (flight != null && pad != null) pad.StopCoroutine(flight);
			flight = null;
			peaks.Clear();
			if (hooks != null) hooks.UnpatchSelf();
			hooks = null;
			item = null;
			pad = null;
			AccessTools.Method(recorder, "Stop").Invoke(null, null);
			return "{\"ok\":true}";
		}
		if (mode == "arm" || mode == "arm-item") {
			foreach (var stamp in UnityEngine.Object.FindObjectsOfType<RuntimeEntityCreation>()) {
				if (key == stamp.Id + "/" + stamp.CreatorSteamId + "/" + stamp.CreationSequence) pad = stamp.GetComponent<JumpPadScript>();
			}
			if (pad == null) return "{\"ok\":false,\"error\":\"no-pad\"}";
			launched = shakes = callbacks = readyContacts = impulses = limbLaunches = 0;
			minLaunchVelocity = 0f;
			hooks = new Harmony("cuo.acceptance.pad-object");
			var type = typeof(AcceptancePadContact);
			hooks.Patch(AccessTools.Method(typeof(Shaker), "Shake"), prefix: new HarmonyMethod(type.GetMethod("Shake")));
			hooks.Patch(AccessTools.Method(typeof(JumpPadScript), "OnCollisionEnter2D"),
				prefix: new HarmonyMethod(type.GetMethod("BeforeCollision")), postfix: new HarmonyMethod(type.GetMethod("Collision")));
			var sync = typeof(RuntimeEntityCreation).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.EntityEventSync", true);
			hooks.Patch(AccessTools.Method(sync, "OnTrapTriggered"), prefix: new HarmonyMethod(type.GetMethod("Trigger")));
			AccessTools.Method(recorder, "Start").Invoke(null, null);
		}
		var box = pad.GetComponent<BoxCollider2D>().bounds;
		if (mode == "arm-item") flight = pad.StartCoroutine(WatchFlight(box.max.y));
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
		float peakHeight = 0f;
		if (item != null) peaks.TryGetValue(item, out peakHeight);
		var cooldown = (float)AccessTools.Field(typeof(JumpPadScript), "cooldown").GetValue(pad);
		var plays = (int)AccessTools.Method(recorder, "CountAt").Invoke(null, new object[] { "jumppad", (Vector2)pad.transform.position });
		return JsonSerializer.Serialize(new { ok = true, launched, shakes, callbacks, readyContacts, impulses, limbLaunches, minLaunchVelocity, plays, cooldown,
			identity = tag == null ? "" : tag.Id.ToString(), peakHeight, height = item == null ? 0f : item.transform.position.y - box.max.y });
	}
}
