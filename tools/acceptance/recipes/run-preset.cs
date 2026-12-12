// recipe: run-preset
// args: preset=s endless=n
// returns: ok, presetIndex, endless, startingSupplies, error
// Selects the native pre-run preset. Optionally toggles Endless through its actual UI control.
// Never changes a live world or stores a choice for a later menu. The caller starts from this menu.
((System.Func<string>)(() => {
	var preset = {{s:preset}};
	var customize = {{n:endless}} != 0;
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
	if (customize) {
		UnityEngine.UI.Toggle toggle = null;
		foreach (var display in menu.runSettingObjects) {
			if (display != null && display.associated.name == "endless") {
				toggle = display.transform.GetChild(1).GetComponent<UnityEngine.UI.Toggle>();
				break;
			}
		}
		if (toggle == null || toggle.isOn) { return "{\"ok\":false,\"error\":\"no-endless-toggle-change\"}"; }
		toggle.isOn = true;
	}
	var invariant = System.Globalization.CultureInfo.InvariantCulture;
	return "{\"ok\":true,\"presetIndex\":" + menu.currentPreset.ToString(invariant)
		+ ",\"endless\":" + ((bool)menu.runSettings["endless"] ? "true" : "false")
		+ ",\"startingSupplies\":" + ((int)menu.runSettings["startingsupplies"]).ToString(invariant) + "}";
}))()
