// recipe: retail-layer
// args: mode=s
// requires: retail-layer
// serves: retail-layer-5, retail-layer-6, retail-layer-8, retail-layer-9, retail-layer-9-desolate
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceRetailLayer") return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
