// recipe: cannon-guidance
// args: source=s
// returns: ok, hidden, tone, spatial, triggered, timer, alpha, angle, x, y, enabled, visible, duplicate, charged, error
// Exercise a single native charge, the actual injury roll or a live relay before acquisition.
// Use a disposable in-world fixture. Leave the resulting warning visible for inspection.
((System.Func<string>)(() => {
	var source = {{s:source}};
	var camera = PlayerCamera.main;
	var world = WorldGeneration.world;
	if (!camera || !camera.body || !world || world.generatingWorld || world.cutsceneActive
		|| !camera.body.conscious || camera.body.forceNoMovement || Time.deltaTime <= 0f)
		return "{\"ok\":false,\"error\":\"waiting-for-control\"}";
	var body = camera.body;
	var timer = HarmonyLib.AccessTools.Field(typeof(PlayerCamera), "soundCannonWarnTime");
	var hidden = WorldGeneration.GetRunSettingBool("cuohidecannoncue");
	var arrow = camera.soundCannonWarn;
	if (source == "read") {
		var center = Camera.main.WorldToScreenPoint(arrow.bounds.center);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, timer = (float)timer.GetValue(camera),
			alpha = arrow.color.a, visible = arrow.isVisible, x = center.x, y = center.y, angle = arrow.transform.eulerAngles.z });
	}
	var before = new System.Collections.Generic.HashSet<int>();
	foreach (var audio in UnityEngine.Object.FindObjectsOfType<AudioSource>()) before.Add(audio.GetInstanceID());
	var age = world.timeSinceFinishedGeneration;
	var rng = UnityEngine.Random.state;
	var health = body.brainHealth;
	var effects = WorldGeneration.runSettings["braindamagefx"];
	var clocks = new System.Collections.Generic.Dictionary<System.Reflection.FieldInfo,object>();
	var holder = new GameObject("Acceptance warning");
	try {
		timer.SetValue(camera, 0f);
		arrow.color = Color.clear;
		bool duplicate = false, charged = false;
		if (source == "injury") {
			// At 94 health, select only the charge hallucination, with other events skipped.
			// The native method consumes the draws and picks the direction itself.
			int seed = 0;
			for (; seed < 20000; seed++) {
				UnityEngine.Random.InitState(seed);
				if (UnityEngine.Random.value > .94f || UnityEngine.Random.value > .94f
					|| UnityEngine.Random.value < .44f || UnityEngine.Random.value < .025f || UnityEngine.Random.value < .025f
					|| UnityEngine.Random.value > .94f || UnityEngine.Random.value > .94f
					|| UnityEngine.Random.value <= .94f || UnityEngine.Random.value >= .3f) continue;
				var offset = UnityEngine.Random.insideUnitCircle;
				if (UnityEngine.Random.value <= .94f && UnityEngine.Random.value <= .94f) break;
			}
			if (seed >= 20000) return "{\"ok\":false,\"error\":\"no-seed\"}";
			UnityEngine.Random.InitState(seed);
			foreach (var name in new[] { "minuteCheckTime", "halfMinuteCheckTime", "secondCheckTime", "halfSecondCheckTime", "limbBloodUpdateTimer" }) {
				var field = HarmonyLib.AccessTools.Field(typeof(Body), name);
				clocks.Add(field, field.GetValue(body));
				field.SetValue(body, name == "halfMinuteCheckTime" ? 31f : -1f);
			}
			WorldGeneration.runSettings["braindamagefx"] = true;
			body.brainHealth = 94f;
			HarmonyLib.AccessTools.Method(typeof(Body), "HandlePeriodicChecks").Invoke(body, null);
		} else if (source == "local" || source == "relay") {
			holder.transform.position = body.transform.position + Vector3.right * .4f;
			new GameObject("Aim").transform.SetParent(holder.transform, false);
			var cannon = holder.AddComponent<SoundCannon>();
			world.timeSinceFinishedGeneration = Mathf.Max(6f, age);
			var relay = HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.World.SoundCannonCue"), "Replay");
			var call = new object[] { (Vector2)holder.transform.position };
			var active = HarmonyLib.AccessTools.Field(typeof(SoundCannon), "charging");
			if (source == "relay") {
				relay.Invoke(null, call);
				if ((bool)active.GetValue(cannon)) return "{\"ok\":false,\"error\":\"relay-triggered-hit\"}";
			} else {
				HarmonyLib.AccessTools.Field(typeof(SoundCannon), "checkTime").SetValue(cannon, -1f);
			}
			var update = HarmonyLib.AccessTools.Method(typeof(SoundCannon), "Update");
			if (source == "local") update.Invoke(cannon, null);
			var first = (float)timer.GetValue(camera);
			timer.SetValue(camera, first * .5f);
			if (source == "relay") {
				HarmonyLib.AccessTools.Field(typeof(SoundCannon), "checkTime").SetValue(cannon, -1f);
				update.Invoke(cannon, null);
			} else {
				relay.Invoke(null, call);
			}
			duplicate = (float)timer.GetValue(camera) != first * .5f;
			charged = (bool)active.GetValue(cannon) && (float)HarmonyLib.AccessTools.Field(typeof(SoundCannon), "chargeTime").GetValue(cannon) > 0;
			timer.SetValue(camera, first);
		} else return "{\"ok\":false,\"error\":\"source\"}";
		var tone = 0;
		var spatial = 0f;
		foreach (var audio in UnityEngine.Object.FindObjectsOfType<AudioSource>()) {
			if (before.Contains(audio.GetInstanceID()) || !audio.clip || audio.clip.name != "sonarcharge") continue;
			tone++;
			spatial += audio.spatialBlend;
		}
		var triggered = (float)timer.GetValue(camera);
		camera.HandleLineOfSight();
		var seconds = (float)timer.GetValue(camera);
		var screen = Camera.main.WorldToScreenPoint(arrow.bounds.center);
		var angle = arrow.transform.eulerAngles.z;
		var alpha = arrow.color.a;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, hidden, tone, spatial, triggered, timer = seconds, alpha, angle, x = screen.x, y = screen.y, enabled = arrow.enabled && arrow.gameObject.activeInHierarchy, duplicate, charged });
	} finally {
		holder.SetActive(false);
		UnityEngine.Object.Destroy(holder);
		foreach (var pair in clocks) pair.Key.SetValue(body, pair.Value);
		body.brainHealth = health;
		WorldGeneration.runSettings["braindamagefx"] = effects;
		world.timeSinceFinishedGeneration = age;
		UnityEngine.Random.state = rng;
	}
}))()
