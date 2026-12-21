// recipe: key-hold
// args: bind=s action=s
// serves: container-move-snapshot-only-sync row A1g (the game's container-expansion branch reads
//         Input.GetKey(KeyBinds.GetBind("expanddesc")), so the kind needs a HELD key)
// returns: ok, bind, key, action, staged, answered, held, error, detail
//
// Stages the game's own bind through Acceptance VirtualInput. `down` and `up` change the staged state
// without addressing a window or changing focus; `read` checks the same Held query the game's patched
// input path answers. A gameplay verdict still comes from the game's own state after it has had a frame
// to process the input, not from the recipe's staging result.
((System.Func<string>)(() => {
	var bind = {{s:bind}};
	var action = {{s:action}};
	if (action != "down" && action != "up" && action != "read") { return "{\"ok\":false,\"error\":\"bad-action\",\"detail\":\"action must be down, up or read\"}"; }
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	System.Type virtualInput = null;
	System.Type binds = null;
	for (var i = 0; i < assemblies.Length && (virtualInput == null || binds == null); i++) {
		System.Type[] types = null;
		try { types = assemblies[i].GetTypes(); } catch { types = null; }
		if (types == null) { continue; }
		for (var j = 0; j < types.Length; j++) {
			if (virtualInput == null && types[j].Name == "VirtualInput") { virtualInput = types[j]; }
			if (binds == null && types[j].Name == "KeyBinds") { binds = types[j]; }
		}
	}
	if (virtualInput == null) { return "{\"ok\":false,\"error\":\"no-virtual-input\"}"; }
	if (binds == null) { return "{\"ok\":false,\"error\":\"no-key-binds\"}"; }
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
	var key = (UnityEngine.KeyCode)binds.GetMethod("GetBind", flags).Invoke(null, new object[] { bind });
	if (key == UnityEngine.KeyCode.None) { return "{\"ok\":false,\"error\":\"no-bind\",\"detail\":\"the game has no key bound to '" + bind + "'\"}"; }
	if ((int)key >= 323 && (int)key <= 329) { return "{\"ok\":false,\"error\":\"mouse-bind-refused\",\"detail\":\"the game binds '" + bind + "' to " + key.ToString() + "; this recipe holds keys only\"}"; }
	virtualInput.GetMethod("Install", flags).Invoke(null, new object[] { false });
	if (action == "down") { virtualInput.GetMethod("PressKey", flags).Invoke(null, new object[] { key }); }
	if (action == "up") { virtualInput.GetMethod("ReleaseKey", flags).Invoke(null, new object[] { key }); }
	var answerMethod = virtualInput.GetMethod("TryAnswerKey", flags);
	var heldQuery = System.Enum.Parse(answerMethod.GetParameters()[1].ParameterType, "Held");
	var answerArgs = new object[] { key, heldQuery, false };
	var answered = (bool)answerMethod.Invoke(null, answerArgs);
	var held = answered && (bool)answerArgs[2];
	var staged = ((int)virtualInput.GetProperty("StagedKeyCount", flags).GetValue(null, null)).ToString(System.Globalization.CultureInfo.InvariantCulture);
	return "{\"ok\":true,\"bind\":\"" + bind.Replace("\"", "''") + "\",\"key\":\"" + key.ToString() + "\",\"action\":\"" + action + "\",\"staged\":" + staged + ",\"answered\":" + (answered ? "true" : "false") + ",\"held\":" + (held ? "true" : "false") + "}";
}))()
