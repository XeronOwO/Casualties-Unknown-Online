// recipe: character-layout
// args: none
// Inspect the native navigation hierarchy and the controls around the portraits.
((System.Func<string>)(() => {
	var menu = PreRunScript.instance;
	if (!menu) return "{\"ok\":false}";
	var list = new System.Collections.Generic.List<string>();
	string PathOf(Transform t) {
		var name = "";
		while (t && t != menu.mainCanvas.transform) {
			name = (t.gameObject.activeSelf ? "/" : "!") + t.name + name;
			t = t.parent;
		}
		return name;
	}
	foreach (var btn in menu.mainCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(true)) {
		var lines = "";
		for (var i=0;i<btn.onClick.GetPersistentEventCount();i++) {
			var obj = btn.onClick.GetPersistentTarget(i);
			lines += " " + (obj == null ? "-" : obj.name) + "." + btn.onClick.GetPersistentMethodName(i);
		}
		if (!lines.Contains("StartRun") && !lines.Contains("SelectCharacter") && !lines.Contains("SetActive")) continue;
		if (btn.transform.IsChildOf(menu.customSettingsMenu)) continue;
		var label = btn.GetComponentInChildren<TMPro.TMP_Text>(true);
		list.Add(PathOf(btn.transform) + " " + (label == null ? "?" : label.text) + " " + btn.IsInteractable() + ":" + lines);
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok = true, run = PathOf(menu.runSettingsScreen.transform), char0 = PathOf(menu.charImages[0].transform), list});
}))()
