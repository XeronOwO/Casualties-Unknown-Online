// recipe: seed-replay
// args: mode=s
// returns: ok, ready, layer, fingerprints, file
// Arm before starting. Compare both peers before item reconciliation. Optional
// dumps go to the isolated run directory and contain only generated content.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	System.Type type = null;
	foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies()) {
		type = assembly.GetType("CasualtiesUnknownOnline.Acceptance.SeedReplayRecorder", false);
		if (type != null) break;
	}
	if (type == null) return "{\"ok\":false,\"error\":\"missing-recorder\"}";
	const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	if (mode == "arm") type.GetMethod("Arm", all).Invoke(null, null);
	if (mode == "stop") type.GetMethod("Stop", all).Invoke(null, null);
	if (mode == "advance-live-random") {
		for (int i = 0; i < 4111; i++) UnityEngine.Random.Range(0, 65536);
	}
	var rows = (string[])type.GetMethod("Read", all).Invoke(null, null);
	string file = "";
	if (mode == "dump" && rows.Length > 0) {
		var root = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
		if (string.IsNullOrEmpty(root) || !System.IO.Path.IsPathRooted(root)) return "{\"ok\":false,\"error\":\"no-isolation\"}";
		file = "seed-table-" + System.Diagnostics.Process.GetCurrentProcess().Id + "-" + Time.frameCount + ".txt";
		System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(root)), file), rows);
	}
	var prints = new System.Collections.Generic.Dictionary<string,string>();
	string layer = "";
	var hashes = new System.Collections.Generic.Dictionary<string,ulong>();
	var counts = new System.Collections.Generic.Dictionary<string,int>();
	foreach (var line in rows) {
		var key = line.Substring(0, line.IndexOf(' '));
		if (key == "layer") layer = line;
		if (!hashes.ContainsKey(key)) { hashes[key] = 14695981039346656037UL; counts[key] = 0; }
		var value = hashes[key];
		foreach (char ch in line) { value = unchecked((value ^ ch) * 1099511628211UL); }
		hashes[key] = unchecked((value ^ 10UL) * 1099511628211UL);
		counts[key]++;
	}
	foreach (var pair in hashes) {
		prints[pair.Key] = counts[pair.Key] + "/" + pair.Value.ToString("X16");
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok=true, ready=rows.Length > 0, layer, fingerprints=prints, file
	});
}))()
