// recipe: mod-join-rule
// args: action=s choice=n
// serves: mod-join-rule
// returns: ok, frame, picker, open, label, choice, value, saved, fits, expectedHelp
// Use the live dropdown and its option buttons in the disposable host profile.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var choice = (int){{n:choice}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var root = System.Environment.GetEnvironmentVariable("CUO_CONFIG_ROOT");
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var editor = System.Type.GetType("CasualtiesUnknownOnline.LocalizationConfigEditor, CasualtiesUnknownOnline", true);
	var config = editor.GetField("_config", fields).GetValue(services.GetService(editor));
	var file = (string)config.GetType().GetProperty("ConfigFilePath").GetValue(config, null);
	if (string.IsNullOrEmpty(root) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0
		|| !string.Equals(System.IO.Path.GetFullPath(root), System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file)), System.StringComparison.OrdinalIgnoreCase))
		return "{\"ok\":false,\"error\":\"requires-isolated-profile\"}";
	var window = GameObject.Find("CUO Online UI Window");
	var names = new[] { "allow", "warn", "require" };
	var current = ((CasualtiesUnknownOnline.Runtime.Session.HostRules.HostRulesService)services.GetService(
		typeof(CasualtiesUnknownOnline.Runtime.Session.HostRules.HostRulesService))).Current.NativeBindingParity;
	var value = current.ToString().ToLowerInvariant();
	var heading = locale.T("admin.rule_native_binding_parity");
	var expected = locale.T("admin.parity_" + value);
	TMPro.TMP_Dropdown target = null;
	var fits = false;
	if (window) {
		foreach (var field in window.GetComponentsInChildren<TMPro.TMP_Dropdown>()) {
			if (field.options.Count == names.Length && field.options[0].text == locale.T("admin.parity_allow")) target = field;
		}
		foreach (var text in window.GetComponentsInChildren<TMPro.TMP_Text>()) {
			if (text.text.Contains(expected) && !text.isTextOverflowing) fits = true;
		}
	}
	if (action == "open" || action == "choose") {
		if (!target || !target.IsInteractable() || choice < 0 || choice >= names.Length || target.options[choice].text != locale.T("admin.parity_" + names[choice]))
			return "{\"ok\":false,\"error\":\"invalid-choice\"}";
		var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
		if (action.EndsWith("open")) target.OnPointerClick(pointer);
		else {
			UnityEngine.UI.Toggle option = null;
			foreach (var view in window.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()) {
				if (view.name != "Dropdown List") continue;
				foreach (var item in view.content.GetComponentsInChildren<UnityEngine.UI.Toggle>()) {
					var label = item.GetComponentInChildren<TMPro.TMP_Text>();
					if (label && label.text == target.options[choice].text && !label.isTextOverflowing) option = item;
				}
			}
			if (!option || !option.IsInteractable()) return "{\"ok\":false,\"error\":\"no-readable-option\"}";
			option.OnPointerClick(pointer);
		}
	}
	var saved = System.Array.IndexOf(System.IO.File.ReadAllLines(file), "NativeBindingParity = " + value) >= 0;
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame = Time.frameCount, picker = target != null, open = target && target.IsExpanded,
		label = heading, choice = expected, value, saved, fits = fits && (!target || (!target.captionText.isTextOverflowing && target.captionText.text == expected)),
		expectedHelp = locale.T("admin.parity_help")
	});
}))()
