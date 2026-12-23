// recipe: sleep-recovery-probe
// args: none
// serves: player-energy-recovery-rate
// returns: ok, rate, samples, error
//
// Compares the native sleep-quality recovery term with the Harmony replacement
// on the local body, using the active host-rule rate on this client.
((System.Func<string>)(() => {
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
	var findType = new System.Func<string, System.Type>((name) => {
		foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies()) {
			var found = assembly.GetType(name, false);
			if (found != null) { return found; }
		}
		return null;
	});
	var bridge = findType("CasualtiesUnknownOnline.GameAdapter.PatchBridge");
	var ports = bridge?.GetProperty("Sleep", Flags)?.GetValue(null, null);
	var sleepPort = findType("CasualtiesUnknownOnline.GameAdapter.ISleepPatchPort");
	var rateMethod = sleepPort?.GetMethod("EnergyRecoveryRate", Flags);
	var patch = findType("CasualtiesUnknownOnline.GameAdapter.Patches.BodyNapPatch+EnergyRecoveryPatch");
	var recovery = patch?.GetMethod("Recovery", Flags);
	var qualityType = typeof(Body).GetNestedType("SleepQuality", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
	var native = typeof(Body).GetMethod("SleepQualityToRegen", Flags);
	if (rateMethod == null || recovery == null || qualityType == null || native == null) { return "{\"ok\":false,\"error\":\"recovery-probe-unavailable\"}"; }
	var rate = (float)rateMethod.Invoke(ports, new object[] { body });
	var samples = new System.Collections.Generic.List<object>();
	foreach (var quality in System.Enum.GetValues(qualityType)) {
		var original = System.Convert.ToSingle(native.Invoke(body, new[] { quality }));
		var scaled = System.Convert.ToSingle(recovery.Invoke(null, new object[] { body, quality }));
		samples.Add(new { quality = quality.ToString(), original, scaled, expected = original * rate });
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, rate, samples });
}))()
