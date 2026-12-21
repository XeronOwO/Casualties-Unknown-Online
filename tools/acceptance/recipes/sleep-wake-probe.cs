// recipe: sleep-wake-probe
// args: mode=s
// serves: voluntary-wake
// returns: ok, sleeping, readiness, wakeResult, error
//
// Exercises the local wake service against a controlled body state; no OS input
// is sent. Voluntary and forced fixtures are deliberately distinct.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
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
	if (mode == "voluntary" || mode == "forced") {
		body.energy = 0f;
		body.consciousness = 10f;
		body.sleeping = true;
		var trackerType = findType("CasualtiesUnknownOnline.GameAdapter.Character.LocalNapTracker");
		if (trackerType == null) { return "{\"ok\":false,\"error\":\"nap-tracker-unavailable\"}"; }
		var tracker = body.GetComponent(trackerType) ?? body.gameObject.AddComponent(trackerType);
		trackerType.GetField("VoluntaryNap", Flags)?.SetValue(tracker, mode == "voluntary");
		var forced = typeof(Body).GetField("forcedSleepQuality", Flags);
		if (mode == "forced") {
			var quality = System.Enum.Parse(typeof(Body.SleepQuality), "Bad");
			if (forced != null) { forced.SetValue(body, quality); }
		}
		else if (forced != null) { forced.SetValue(body, null); }
	}
	if (mode == "clear" || mode == "awake") {
		body.sleeping = false;
		if (mode == "awake") {
			body.energy = 100f;
			body.consciousness = 80f;
		}
		var trackerType = findType("CasualtiesUnknownOnline.GameAdapter.Character.LocalNapTracker");
		var tracker = trackerType != null ? body.GetComponent(trackerType) : null;
		if (tracker != null) { trackerType.GetField("VoluntaryNap", Flags)?.SetValue(tracker, false); }
		var forced = typeof(Body).GetField("forcedSleepQuality", Flags);
		if (forced != null) { forced.SetValue(body, null); }
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var wakeType = findType("CasualtiesUnknownOnline.Runtime.GameAdapter.ILocalVoluntaryWake");
	var wake = services != null && wakeType != null ? services.GetService(wakeType) : null;
	if (wake == null) { return "{\"ok\":false,\"error\":\"wake-service-unavailable\"}"; }
	var readiness = wakeType.GetMethod("Readiness", Flags)?.Invoke(wake, null)?.ToString() ?? "unknown";
	var wakeResult = mode == "wake" ? wakeType.GetMethod("TryWake", Flags)?.Invoke(wake, null)?.ToString() : null;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, sleeping = body.sleeping, readiness, wakeResult });
}))()
