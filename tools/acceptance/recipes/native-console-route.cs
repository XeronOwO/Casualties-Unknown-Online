// recipe: native-console-route
// args: line=s
// returns: ok, active, opened, noclip, error, historyCount, lastHistory, inputCleared, lineCount, lastKey, lastLine, nativeLogCount, nativeLastLog
// Exercise the game's own entry point with a small allowlist of test commands.
((System.Func<string>)(() => {
	var native = ConsoleScript.instance;
	if (!native) { return "{\"ok\":false,\"error\":\"no-console\"}"; }
	var line = {{s:line}};
	if (line == "toggle") { native.ToggleActiveState(); }
	else if (line == "help" || line == "help tp" || line == "clip" || line == "noclip" || line == "heal" || line == "skiplayer" || line == "bind list" || line == "repeat 1 0 help_tp") { native.input.text = line; native.ExecuteCommand(line); }
	else { return "{\"ok\":false,\"error\":\"bad-line\"}"; }
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var editor = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	var last = control != null && control.Lines.Count > 0 ? control.Lines[control.Lines.Count - 1] : null;
	var history = native.executedCommands.Count > 0 ? native.executedCommands[native.executedCommands.Count - 1] : "";
	var nativeLast = native.logs.Count > 0 ? native.logs[native.logs.Count - 1] : "";
	System.Func<string, string> escape = value => (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
	return "{\"ok\":true,\"active\":" + (native.active ? "true" : "false") + ",\"opened\":" + (editor != null && editor.IsOpen ? "true" : "false")
		+ ",\"noclip\":" + (native.noClip ? "true" : "false") + ",\"historyCount\":" + native.executedCommands.Count
		+ ",\"lastHistory\":\"" + escape(history) + "\",\"inputCleared\":" + (native.input.text == "" ? "true" : "false")
		+ ",\"lineCount\":" + (control != null ? control.Lines.Count : 0) + ",\"lastKey\":\"" + escape(last != null ? last.Key : "")
		+ "\",\"lastLine\":\"" + escape(last != null ? last.Text : "") + "\",\"nativeLogCount\":" + native.logs.Count
		+ ",\"nativeLastLog\":\"" + escape(nativeLast) + "\"}";
}))()
