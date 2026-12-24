// recipe: bleeding-patient
// args: none
// returns: ok, alive, blood, bleed, triedRollingLastStand
// Place this fixture near death from blood loss. Leave death, effects, command
// execution and recovery to the running game.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (camera == null || !camera.body || !camera.body.alive) { return "{\"ok\":false}"; }
	var body = camera.body;
	// Use a character whose one chance has already been spent. A successful random
	// last stand restores 75–90 brain health and prevents the intended death.
	body.triedRollingLastStand = true;
	var limb = body.limbs[4];
	limb.skinHealth = 20f;
	limb.bleedAmount = 42f;
	body.bloodVolume = -95f;
	body.bloodOxygen = 0f;
	body.brainHealth = 1.5f;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, alive = body.alive, blood = body.bloodVolume, bleed = limb.bleedAmount, body.triedRollingLastStand });
}))()
