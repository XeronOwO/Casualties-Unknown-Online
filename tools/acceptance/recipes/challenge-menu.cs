// recipe: challenge-menu
// args: none
// serves: extra-challenges
// returns: ok, locale, masks, manual, labels
((System.Func<string>)(() => {
	var menu = PreRunScript.instance;
	if (menu == null || menu.runSettingObjects == null || WorldGeneration.world != null) return "{\"ok\":false}";
	var masks = new System.Collections.Generic.List<string>();
	var labels = new System.Collections.Generic.List<string>();
	var manual = true;
	foreach (var preset in new[] { "desolate", "unchipped", "desolate", "endless", "desolate", "relaxed", "normal", "paradise", "desolate" }) {
		menu.ApplyPreset(preset);
		var mask = "";
		foreach (var row in menu.runSettingObjects) {
			var key = row.associated.name;
			if (!key.StartsWith("cuo", System.StringComparison.Ordinal)) continue;
			var toggle = row.transform.GetChild(1).GetComponent<UnityEngine.UI.Toggle>();
			var value = (bool)menu.runSettings[key];
			mask += toggle.isOn != value ? "?" : value ? "1" : "0";
			if (masks.Count != 0) continue;
			var label = row.transform.GetChild(0).gameObject;
			var hit = new UnityEngine.EventSystems.RaycastResult { gameObject = label };
			var tooltip = UIUtil.GetUITooltip(new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult> { hit });
			if (tooltip.Item1 != label.GetComponent<TMPro.TextMeshProUGUI>().text || string.IsNullOrEmpty(tooltip.Item1)
				|| string.IsNullOrEmpty(tooltip.Item2) || tooltip.Item2.Contains(key)) manual = false;
			labels.Add(tooltip.Item1 + ": " + tooltip.Item2);
			toggle.isOn = !value;
			if ((bool)menu.runSettings[key] == value || menu.currentPreset != 6) manual = false;
		}
		masks.Add(mask);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, locale = Locale.currentLangName, masks = string.Join(",", masks), manual, labels });
}))()
