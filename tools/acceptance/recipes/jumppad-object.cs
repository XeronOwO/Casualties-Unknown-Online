// recipe: jumppad-object
// args: mode=s key=s id=s
// requires: jumppad-object
// serves: jumppad-object
((System.Func<string>)(() => {
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	for (var i = assemblies.Length - 1; i >= 0; i--) {
		var type = assemblies[i].GetType("AcceptancePadContact", false);
		if (type != null) return (string)type.GetMethod("Run").Invoke(null, new object[] { {{s:mode}}, {{s:key}}, {{s:id}} });
	}
	return "{\"ok\":false,\"error\":\"missing-probe\"}";
}))()
