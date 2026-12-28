// recipe: challenge-live
// args: none
// serves: run-settings, extra-challenges
// returns: ok, mask, neutralized, progress, charging, cue, direct
((System.Func<string>)(() => {
	var body = PlayerCamera.main.body;
	var mask = "";
	foreach (var key in new[] { "cuohidecannoncue", "cuoconcealedtraps", "cuomorefoglayers", "cuonolaststandguarantee", "cuohardamputation", "cuoweakantivenom", "cuocactusknockdown" }) {
		mask += !WorldGeneration.runSettings.ContainsKey(key) ? "?" : WorldGeneration.GetRunSettingBool(key) ? "1" : "0";
	}
	// A single fixed stroke, with no render-time wound, and the registered injection callback.
	var ui = MinigameBase.main;
	var position = ui.handPos;
	var velocity = ui.handVelocity;
	var venom = body.venomTotal;
	var camera = PlayerCamera.main;
	var world = WorldGeneration.world;
	var age = world.timeSinceFinishedGeneration;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var timer = typeof(PlayerCamera).GetField("soundCannonWarnTime", flags);
	var direction = typeof(PlayerCamera).GetField("soundCannonPos", flags);
	var oldTime = timer.GetValue(camera);
	var oldColor = camera.soundCannonWarn.color;
	var oldAngle = camera.soundCannonWarn.transform.rotation;
	var oldPos = direction.GetValue(camera);
	var holder = new GameObject("Acceptance charge");
	try {
		// A single native Update, without a building, trigger, projectile or second frame.
		holder.transform.position = body.transform.position;
		new GameObject("Aim").transform.SetParent(holder.transform, false);
		var cannon = holder.AddComponent<SoundCannon>();
		world.timeSinceFinishedGeneration = Mathf.Max(6f, age);
		timer.SetValue(camera, 0f);
		typeof(SoundCannon).GetField("checkTime", flags).SetValue(cannon, -1f);
		typeof(SoundCannon).GetMethod("Update", flags).Invoke(cannon, null);
		var charging = (bool)typeof(SoundCannon).GetField("charging", flags).GetValue(cannon);
		camera.HandleLineOfSight();
		var cue = (float)timer.GetValue(camera);
		timer.SetValue(camera, 0f);
		camera.WarnSoundCannon(Vector2.right);
		camera.HandleLineOfSight();
		var direct = (float)timer.GetValue(camera);
		var saw = new AmputationMinigame(body.limbs[5]);
		ui.handPos = new Vector2(0f, saw.maxHandPos);
		ui.handVelocity = new Vector2(100f, 0f);
		saw.PhysicsUpdate(1f / 60f);
		body.venomTotal = 120f;
		Liquids.Registry["antivenom"].onHealthUse(50f, body.limbs[5]);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mask, neutralized = 120f - body.venomTotal, progress = saw.cutProgress, charging, cue, direct });
	} finally {
		holder.SetActive(false);
		UnityEngine.Object.Destroy(holder);
		world.timeSinceFinishedGeneration = age;
		timer.SetValue(camera, oldTime);
		camera.soundCannonWarn.color = oldColor;
		camera.soundCannonWarn.transform.rotation = oldAngle;
		direction.SetValue(camera, oldPos);
		body.venomTotal = venom;
		ui.handPos = position;
		ui.handVelocity = velocity;
	}
}))()
