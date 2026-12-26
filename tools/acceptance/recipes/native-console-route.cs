// recipe: native-console-route
// args: line=s
// returns: ok, strengthXp, active, opened, noclip, error, historyCount, lastHistory, historyDelta, inputCleared, lineCount, lineDelta, lastKey, lastLine, nativeLogCount, nativeLogDelta, nativeLastLog, bindCount, testBindKey, customCommandCount, configDigest
// serves: direct-commands
// Exercise the game's own entry point with a small allowlist of read-only or temporary test commands.
((System.Func<string>)(() => {
	var native = ConsoleScript.instance;
	if (!native) { return "{\"ok\":false,\"error\":\"no-console\"}"; }
	var line = {{s:line}};
	var actualLine = line;
	var testBindKey = "";
	var beforeLines = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	var beforeLineCount = beforeLines != null ? beforeLines.Lines.Count : 0;
	var beforeHistoryCount = native.executedCommands.Count;
	var beforeNativeLogCount = native.logs.Count;
	var perform = true;
	if (line == "toggle") { native.ToggleActiveState(); perform = false; }
	else if (line == "read") { perform = false; }
	else if (line == "bind add candidate") {
		var candidates = new[] { "F24", "F23", "F22", "F21", "F20", "F19", "F18", "F17", "F16", "F15", "F14", "F13" };
		for (var i = 0; i < candidates.Length; i++) {
			UnityEngine.KeyCode key;
			if (!System.Enum.TryParse<UnityEngine.KeyCode>(candidates[i], out key)) { continue; }
			if (native.customBinds.ContainsKey(key) || native.settings.customBinds.ContainsKey(candidates[i])) { continue; }
			testBindKey = candidates[i];
			actualLine = "bind add " + testBindKey + " help_tp";
			break;
		}
		if (testBindKey == "") { return "{\"ok\":false,\"error\":\"no-unused-test-bind-key\"}"; }
	}
	else if (line.StartsWith("bind cleanup ", System.StringComparison.Ordinal)) {
		var keyName = line.Substring("bind cleanup ".Length);
		UnityEngine.KeyCode key;
		if (!System.Enum.TryParse<UnityEngine.KeyCode>(keyName, out key) || key.ToString() != keyName || keyName.Length < 3 || keyName[0] != 'F') { return "{\"ok\":false,\"error\":\"bad-cleanup-key\"}"; }
		string configured;
		if (!native.customBinds.TryGetValue(key, out configured) || configured != "help_tp" || !native.settings.customBinds.TryGetValue(keyName, out configured) || configured != "help_tp") { return "{\"ok\":false,\"error\":\"test-bind-not-owned\"}"; }
		native.customBinds.Remove(key);
		native.settings.customBinds.Remove(keyName);
		perform = false;
	}
	else if (line == "addcustomcommand help_tp CUO_test_alias help_tp" && ConsoleScript.SearchExact("help_tp") != null) { return "{\"ok\":false,\"error\":\"test-alias-name-in-use\"}"; }
	else if (line == "addcustomcommand kick CUO_test_alias help" && ConsoleScript.SearchExact("kick") != null) { return "{\"ok\":false,\"error\":\"test-alias-name-in-use\"}"; }
	else if (line == "removecustomcommand help_tp" || line == "removecustomcommand kick") {
		var name = line.Substring("removecustomcommand ".Length);
		var owned = false;
		for (var i = 0; i < native.settings.customCommands.Count; i++) {
			var parts = native.settings.customCommands[i].Split(' ');
			if (parts.Length >= 3 && parts[0] == name && parts[1] == "CUO_test_alias") { owned = true; break; }
		}
		if (!owned) { return "{\"ok\":false,\"error\":\"test-alias-not-owned\"}"; }
	}
	else if (line == "log CUO_local_check" || line == "help" || line == "help tp" || line == "?" || line == "list" || line == "clip" || line == "noclip" || line == "heal" || line == "addxp str 1" || line == "coagulate" || line == "unchipped false" || line == "DuneMode" || line == "repeat 1 0 dunemode" || line == "SpawnCharacter 2 player" || line == "repeat 1 0 spawncharacter_1_player" || line == "skiplayer" || line == "bind list" || line == "repeat 1 0 help_tp" || line == "clear" || line == "kick no-such-player" || line == "addcustomcommand help_tp CUO_test_alias help_tp" || line == "addcustomcommand kick CUO_test_alias help") { }
	else { return "{\"ok\":false,\"error\":\"bad-line\"}"; }
	if (perform) { native.input.text = actualLine; native.ExecuteCommand(actualLine); }
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var editor = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	var last = control != null && control.Lines.Count > 0 ? control.Lines[control.Lines.Count - 1] : null;
	var history = native.executedCommands.Count > 0 ? native.executedCommands[native.executedCommands.Count - 1] : "";
	var nativeLast = native.logs.Count > 0 ? native.logs[native.logs.Count - 1] : "";
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	var strengthXp = body != null && body.skills != null ? body.skills.expSTR : -1f;
	var digest = "missing";
	if (System.IO.File.Exists(ConsoleScript.configPath)) { using (var sha = System.Security.Cryptography.SHA256.Create()) { digest = System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(ConsoleScript.configPath))).Replace("-", ""); } }
	System.Func<string, string> escape = value => (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
	return "{\"ok\":true,\"strengthXp\":" + strengthXp.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ",\"active\":" + (native.active ? "true" : "false") + ",\"opened\":" + (editor != null && editor.IsOpen ? "true" : "false")
		+ ",\"noclip\":" + (native.noClip ? "true" : "false") + ",\"historyCount\":" + native.executedCommands.Count
		+ ",\"lastHistory\":\"" + escape(history) + "\",\"historyDelta\":" + (native.executedCommands.Count - beforeHistoryCount)
		+ ",\"inputCleared\":" + (native.input.text == "" ? "true" : "false") + ",\"lineCount\":" + (control != null ? control.Lines.Count : 0)
		+ ",\"lineDelta\":" + (control != null ? control.Lines.Count - beforeLineCount : 0) + ",\"lastKey\":\"" + escape(last != null ? last.Key : "")
		+ "\",\"lastLine\":\"" + escape(last != null ? last.Text : "") + "\",\"nativeLogCount\":" + native.logs.Count
		+ ",\"nativeLogDelta\":" + (native.logs.Count - beforeNativeLogCount) + ",\"nativeLastLog\":\"" + escape(nativeLast)
		+ "\",\"bindCount\":" + native.customBinds.Count + ",\"testBindKey\":\"" + escape(testBindKey)
		+ "\",\"customCommandCount\":" + native.settings.customCommands.Count + ",\"configDigest\":\"" + digest + "\"}";
}))()
