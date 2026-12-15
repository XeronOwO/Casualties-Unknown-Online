// recipe: retail-crystals
// args: mode=s key=s wanted=s
// requires: retail-crystals
// serves: retail-layer-8
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceRetailCrystals") return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}}, {{s:key}}, {{s:wanted}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
