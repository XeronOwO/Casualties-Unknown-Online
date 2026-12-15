// recipe: jumppad-object
// args: mode=s key=s id=s
// requires: jumppad-object
// serves: jumppad-object
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptancePadContact") return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}}, {{s:key}}, {{s:id}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
