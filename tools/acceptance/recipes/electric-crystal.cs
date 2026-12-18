// recipe: electric-crystal
// args: mode=s
// requires: electric-crystal
// serves: electric-crystal-contact
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name != "AcceptanceElectricCrystal") continue;
			type.GetMethod("Arm").Invoke(null, new object[] { {{s:mode}} == "arm" });
			return "{\"ok\":true}";
		}
	}
	return "{\"ok\":false,\"error\":\"missing-crystal-fixture\"}";
}))()
