// recipe: lockpick-pain-guard
// args: mode=s
// returns: ok, trace, running, pain, baseline, progress, health, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	System.Type guard = null;
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceLockpickPainGuard") { guard = type; break; }
		}
		if (guard != null) { break; }
	}
	if (guard == null) { return "{\"ok\":false,\"error\":\"no-guard\"}"; }
	if (mode == "start") {
		var started = (string)guard.GetMethod("Start").Invoke(null, null);
		if (started != "started") { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = started }); }
	}
	if (mode == "stop") { guard.GetMethod("Stop").Invoke(null, null); }
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, trace = guard.GetField("Trace").GetValue(null), running = guard.GetField("Running").GetValue(null),
		pain = guard.GetField("Pain").GetValue(null), baseline = guard.GetField("Baseline").GetValue(null),
		progress = guard.GetField("Progress").GetValue(null), health = guard.GetField("Health").GetValue(null)
	});
}))()
