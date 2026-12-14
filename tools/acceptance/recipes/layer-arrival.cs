// recipe: layer-arrival
// args: mode=s
// requires: layer-arrival
// serves: layer-arrival
// returns: ok, holding, polls, finishes, titles, correctTitle, light, correctLight, depth, chance, active, index, flooded, placed, removed, pending, bands, atFade, placement, descriptions, stale, delayMs, terrain, liquids, random, retired, terminal, landed, resurrected
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceLayerArrival") return (string)type.GetMethod("Run").Invoke(null, new object[] { mode });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
