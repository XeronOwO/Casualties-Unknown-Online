// recipe: sleep-mood-step
// args: rate=n end=s
// serves: sleep-mood-recovery
// returns: ok, rate, low, energy, positive, neutral, unconscious, awake, sleeping, medication, error
//
// Run individual native body steps on the owned sleeper in one frame, outside the
// independent periodic normalization. Use the real wake threshold for the final step.
((System.Func<string>)(() => {
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null || !body.sleeping || !body.alive) { return "{\"ok\":false,\"error\":\"no-live-sleeper\"}"; }
	var rate = (float){{n:rate}};
	var end = {{s:end}} == "yes";
	var handle = typeof(Body).GetMethod("HandleBody", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
	var args = new object[] { body.GetComponent<Painkillers>() };
	var dt = UnityEngine.Time.deltaTime;
	var baseMood = dt * 0.01f * WorldGeneration.GetRunSettingFloat("moodnormalizationrate");
	var baseEnergy = dt * 0.4f * body.SleepQualityToRegen(body.forcedSleepQuality ?? body.curSleep)
		* WorldGeneration.GetRunSettingFloat("sleepcyclespeed") * body.sleepCycleSpeed;
	if (baseMood <= 0f || baseEnergy <= 0f) { return "{\"ok\":false,\"error\":\"no-native-step\"}"; }
	var originalMood = body.happiness;
	var originalEnergy = body.energy;
	var originalConsciousness = body.consciousness;
	var originalHunger = body.hunger;
	var originalThirst = body.thirst;
	try {
		var step = new System.Action<float, float, bool>((start, consciousness, sleep) => {
			body.happiness = start;
			body.energy = 1f;
			body.consciousness = consciousness;
			body.sleeping = sleep;
			handle.Invoke(body, args);
		});
		// All players sleeping can advance several game seconds in one frame.
		// Keep the rate sample away from neutral and exercise saturation separately.
		var distance = (rate + 2f) * baseMood;
		step(-distance, 10f, true);
		var low = (body.happiness + distance) / baseMood;
		var energy = (body.energy - 1f) / baseEnergy;
		step(distance, 10f, true);
		var positive = (distance - body.happiness) / (0.5f * baseMood);
		step(-0.25f * baseMood * rate, 10f, true);
		var neutral = body.happiness;
		step(-0.125f, 0f, false);
		var unconscious = !body.conscious && body.happiness == -0.125f;
		body.hunger = 90f;
		body.thirst = 90f;
		step(-0.125f, 90f, false);
		var awake = body.conscious && body.happiness == -0.125f;
		body.sleeping = true;
		body.energy = end ? 100f : originalEnergy;
		body.consciousness = 10f;
		body.happiness = originalMood;
		if (end) { handle.Invoke(body, args); }
		var ok = System.Math.Abs(low - rate) < 0.005f && System.Math.Abs(energy - rate) < 0.005f
			&& System.Math.Abs(positive - 1f) < 0.005f && neutral == 0f && unconscious && awake && body.sleeping != end;
		return System.Text.Json.JsonSerializer.Serialize(new { ok, rate, baseMood, low, energy, positive, neutral, unconscious, awake,
			sleeping = body.sleeping, medication = body.GetComponent<SleepingPills>()?.amount ?? 0f });
	}
	finally {
		body.happiness = originalMood;
		body.energy = end ? 100f : originalEnergy;
		body.consciousness = end ? 80f : originalConsciousness;
		body.hunger = originalHunger;
		body.thirst = originalThirst;
		if (!end) { body.sleeping = true; }
	}
}))()
