// recipe: sawblade-contact
// args: mode=s x=n y=n
// requires: sawblade-contact
// serves: sawblade-contact
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceSawblade") return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}}, (float){{n:x}}, (float){{n:y}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
