// recipe: online-toggle
// args: control=s action=s
// serves: mod rules and host configuration
// returns: ok, found, enabled, before, after, invoked, error
// A button intent does not exercise a checkbox. Dispatch to the visible page's Unity toggle.
((System.Func<string>)(() => {
	var control = {{s:control}};
	var action = {{s:action}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	if (action == "click") {
		var editor = System.Type.GetType("CasualtiesUnknownOnline.LocalizationConfigEditor, CasualtiesUnknownOnline", true);
		var config = editor.GetField("_config", flags).GetValue(services.GetService(editor));
		var file = (string)config.GetType().GetProperty("ConfigFilePath").GetValue(config, null);
		if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0
			|| !System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(file), ".cuo-acceptance-config.json")))
			return "{\"ok\":false,\"error\":\"requires-backed-up-config\"}";
	}
	var read = new System.Func<object, string, object>((target, name) => target == null ? null : target.GetType().GetField(name, flags)?.GetValue(target));
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IOnlineUiSurface));
	var window = read(read(adapter, "_onlineUiSurface"), "_window");
	var rows = read(read(window, "_rows"), "_rows") as System.Collections.IEnumerable;
	if (rows == null) return "{\"ok\":false,\"error\":\"no-rendered-rows\"}";
	foreach (var row in rows) {
		var views = (System.Collections.IEnumerable)row.GetType().GetProperty("Elements", flags).GetValue(row, null);
		foreach (var view in views) {
			if ((string)read(view, "_id") != control) continue;
			var toggle = read(view, "_toggle") as UnityEngine.UI.Toggle;
			if (!toggle || !toggle.isActiveAndEnabled) continue;
			var before = toggle.isOn;
			var enabled = toggle.IsInteractable();
			var invoked = action == "click" && enabled;
			if (invoked) toggle.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
			return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found = true, enabled, before, after = toggle.isOn, invoked });
		}
	}
	return "{\"ok\":true,\"found\":false}";
}))()
