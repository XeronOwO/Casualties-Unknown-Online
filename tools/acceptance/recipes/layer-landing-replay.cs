// recipe: layer-landing-replay
// args: mode=s state=s
// requires: layer-landing-replay
// serves: layer-arrival-replay
// returns: ok, armed, captured, searches, rows, boundary, samples, x, row, feet, during, after
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceLandingReplay")
				return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}}, {{s:state}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
