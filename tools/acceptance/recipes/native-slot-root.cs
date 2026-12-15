// recipe: native-slot-root
// args: mode=s
// requires: native-slot-root
// serves: native-slots
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		System.Type[] types;
		try { types = assemblies[i].GetTypes(); } catch { continue; }
		foreach (var type in types) {
			if (type.Name == "AcceptanceNativeSlotRoot") return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}} });
		}
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
