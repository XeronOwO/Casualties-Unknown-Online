// recipe: key-tap
// args: key=s action=s
// serves: enter-key-opens-plain-chat
// returns: ok, key, action, staged, answered, held, error, detail
//
// Stages one named Unity KeyCode through Acceptance VirtualInput. Use `key=Return` or `key=Slash` for
// the game's CUO console opener. The game reads its own key state; this recipe never sends input to a
// window or the operating system. Pair `action=down` with `action=up` after the game has processed the
// press, and judge the behavior from the game's own state rather than the staging result.
((System.Func<string>)(() => {
	var name = {{s:key}};
	var action = {{s:action}};
	if (action != "down" && action != "up") { return "{\"ok\":false,\"error\":\"bad-action\",\"detail\":\"action must be down or up\"}"; }
	UnityEngine.KeyCode key;
	try { key = (UnityEngine.KeyCode)System.Enum.Parse(typeof(UnityEngine.KeyCode), name, true); }
	catch { return "{\"ok\":false,\"error\":\"unknown-key\",\"detail\":\"no Unity KeyCode named '" + name.Replace("\"", "''") + "'\"}"; }
	if ((int)key >= 323 && (int)key <= 329) { return "{\"ok\":false,\"error\":\"mouse-key-refused\",\"detail\":\"key-tap stages keyboard keys only\"}"; }
	var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
	System.Type virtualInput = null;
	for (var i = 0; i < assemblies.Length && virtualInput == null; i++) {
		System.Type[] types = null;
		try { types = assemblies[i].GetTypes(); } catch { types = null; }
		if (types == null) { continue; }
		for (var j = 0; j < types.Length; j++) { if (types[j].Name == "VirtualInput") { virtualInput = types[j]; break; } }
	}
	if (virtualInput == null) { return "{\"ok\":false,\"error\":\"no-virtual-input\"}"; }
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
	virtualInput.GetMethod("Install", flags).Invoke(null, new object[] { false });
	if (action == "down") { virtualInput.GetMethod("PressKey", flags).Invoke(null, new object[] { key }); }
	else { virtualInput.GetMethod("ReleaseKey", flags).Invoke(null, new object[] { key }); }
	var answerMethod = virtualInput.GetMethod("TryAnswerKey", flags);
	var heldQuery = System.Enum.Parse(answerMethod.GetParameters()[1].ParameterType, "Held");
	var answerArgs = new object[] { key, heldQuery, false };
	var answered = (bool)answerMethod.Invoke(null, answerArgs);
	var held = answered && (bool)answerArgs[2];
	var staged = ((int)virtualInput.GetProperty("StagedKeyCount", flags).GetValue(null, null)).ToString(System.Globalization.CultureInfo.InvariantCulture);
	return "{\"ok\":true,\"key\":\"" + key.ToString() + "\",\"action\":\"" + action + "\",\"staged\":" + staged + ",\"answered\":" + (answered ? "true" : "false") + ",\"held\":" + (held ? "true" : "false") + "}";
}))()
