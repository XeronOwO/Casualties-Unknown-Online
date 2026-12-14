// recipe: world-drink
// args: mode=s x=n y=n liquid=n
// requires: world-drink
// serves: world-drink
// returns: ok, x, y, before, after, sent, received, type, applied
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceWorldDrink") return (string)type.GetMethod("Run").Invoke(null,
				new object[] { {{s:mode}}, (int){{n:x}}, (int){{n:y}}, (int){{n:liquid}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
