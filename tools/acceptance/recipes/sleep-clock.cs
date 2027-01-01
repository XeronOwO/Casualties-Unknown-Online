// recipe: sleep-clock
// args: mode=s
// serves: sleep-acceleration
// returns: ok, state, other, scale, consciousness, sleeping, shot, error
// Exercise the native shot path. Cap recovery only after a real head hit so
// both peers remain unconscious long enough to observe live rule changes.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var camera = PlayerCamera.main;
	var body = camera != null ? camera.body : null;
	if (body == null || services == null) { return "{\"ok\":false,\"error\":\"no-body-or-services\"}"; }
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var characters = (CasualtiesUnknownOnline.Runtime.Session.CharacterData.ICharacterDataControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.CharacterData.ICharacterDataControl));
	var shot = false;
	if (mode == "hit") {
		var head = body.limbs[0];
		var before = head.muscleHealth;
		var awake = body.conscious && !body.sleeping;
		TurretScript.Shoot(new FireInfo {
			pos = (UnityEngine.Vector2)body.transform.position + UnityEngine.Vector2.up * 3f,
			dir = UnityEngine.Vector2.down, forceHead = true, doTinnitus = false,
			structureDamage = 0f, animalDamage = 0f, playerDamageMultiplier = 0.5f
		});
		// Disfigure can briefly set consciousness back to 30. The case waits for the real blackout.
		shot = awake && head.muscleHealth < before && body.consciousness <= 30f && !body.sleeping && body.alive;
		if (shot) { body.brainHealth = UnityEngine.Mathf.Min(body.brainHealth, 15f); }
	}
	var classify = new System.Func<bool, float, bool, string>((alive, consciousness, sleeping) =>
		!alive ? "dead" : consciousness >= 20f ? "awake" : sleeping ? "sleep" : "knockout");
	var other = "absent";
	foreach (var member in session.Members) {
		if (!member.Handshaken || !member.InWorld) { continue; }
		var health = characters.GetSavedCharacter(member.SteamId)?.Health;
		other = health == null ? "unknown" : classify(health.Alive, health.Consciousness, health.Sleeping);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, state = classify(body.alive, body.consciousness, body.sleeping),
		other, scale = UnityEngine.Time.timeScale, body.consciousness, body.sleeping, shot });
}))()
