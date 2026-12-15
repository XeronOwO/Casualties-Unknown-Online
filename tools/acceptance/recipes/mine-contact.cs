// recipe: mine-contact
// args: mode=s x=n y=n
// requires: mine-contact
// serves: mine-blast
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceMineContact") return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}}, (float){{n:x}}, (float){{n:y}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
