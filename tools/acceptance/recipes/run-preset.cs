// recipe: run-preset
// args: preset=s enable=s traders=n
// returns: ok, presetIndex, enabled, startingSupplies, error
// Selects the native pre-run preset and optional settings through their actual UI controls.
// Never changes a live world or stores a choice for a later menu. The caller starts from this menu.
((System.Func<string>)(() => {
	var preset = {{s:preset}};
	var enable = {{s:enable}};
	var menu = PreRunScript.instance;
	var loading = typeof(PreRunScript).GetField("startedLoading", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
	if (menu == null || menu.runSettingObjects == null || loading == null || (bool)loading.GetValue(menu)
		|| WorldGeneration.world != null) {
		return "{\"ok\":false,\"error\":\"pre-run-menu-not-ready\"}";
	}
	var known = false;
	foreach (var choice in RunSettings.presets) { if (choice.presetName == preset) { known = true; break; } }
	if (!known) { return "{\"ok\":false,\"error\":\"unknown-preset\"}"; }
	menu.ApplyPreset(preset);
	if ({{n:traders}} != 0) {
		foreach (var display in menu.runSettingObjects) {
			if (display != null && display.associated.name == "traderchance") {
				display.transform.GetChild(1).GetComponent<UnityEngine.UI.Slider>().value = 100f;
				break;
			}
		}
		if ((float)menu.runSettings["traderchance"] != 100f) return "{\"ok\":false,\"error\":\"trader-slider\"}";
	}
	var enabled = enable.Length > 0;
	foreach (var key in enable.Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries)) {
		UnityEngine.UI.Toggle toggle = null;
		foreach (var display in menu.runSettingObjects) {
			if (display != null && display.associated.name == key) {
				toggle = display.transform.GetChild(1).GetComponent<UnityEngine.UI.Toggle>();
				break;
			}
		}
		if (toggle == null || toggle.isOn) { return "{\"ok\":false,\"error\":\"no-toggle-change\"}"; }
		toggle.isOn = true;
		enabled = enabled && (bool)menu.runSettings[key];
	}
	var invariant = System.Globalization.CultureInfo.InvariantCulture;
	return "{\"ok\":true,\"presetIndex\":" + menu.currentPreset.ToString(invariant)
		+ ",\"enabled\":" + (enabled ? "true" : "false")
		+ ",\"startingSupplies\":" + ((int)menu.runSettings["startingsupplies"]).ToString(invariant) + "}";
}))()
