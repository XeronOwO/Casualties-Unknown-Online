// recipe: seed-menu
// args: mode=s code=s
// returns: ok, shown, editable, focused, invalid, feedback, x, y, width, height
// Work in the isolated menu and observe the real input and its validation.
((System.Func<string>)(() => {
	var menu = PreRunScript.instance;
	var mode = {{s:mode}};
	var code = {{s:code}};
	if (!menu || WorldGeneration.world || !menu.runSettingsScreen) return "{\"ok\":false,\"error\":\"no-menu\"}";
	if (mode == "open") {
		menu.runSettingsScreen.SetActive(true);
	} else if (mode == "custom") {
		menu.ToggleCustomSettings();
	}
	var fields = menu.runSettingsScreen.GetComponentsInChildren<TMPro.TMP_InputField>(true);
	var field = fields.FirstOrDefault(f => f.name == "World Seed");
	if ((mode == "enter" || mode == "set") && field) {
		if (mode == "enter") field.Select();
		field.text = code == "-" ? "" : code;
	}
	if (mode == "reject" && field && field.text == "CUO1-2-4294967296") {
		menu.StartRun();
	}
	if (mode == "close") {
		if (field) field.DeactivateInputField();
		menu.runSettingsScreen.SetActive(false);
	}
	if (mode == "capture") {
		var root = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
		if (string.IsNullOrEmpty(root) || !System.IO.Path.IsPathRooted(root)) return "{\"ok\":false,\"error\":\"no-isolation\"}";
		var file = "seed-" + System.Diagnostics.Process.GetCurrentProcess().Id + "-" + Time.frameCount + ".png";
		ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(root)), file));
	}
	var bounds = new Vector3[4];
	if (field) ((RectTransform)field.transform).GetWorldCorners(bounds);
	var tips = menu.runSettingsScreen.GetComponentsInChildren<TMPro.TMP_Text>(true);
	var tip = tips.FirstOrDefault(x => x.name == "World Seed Hint");
	if (menu.customSettingContent.childCount == 0) return "{\"ok\":false,\"error\":\"no-rows\"}";
	var top = menu.customSettingContent.GetChild(0) as RectTransform;
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok=true, value=field ? field.text : "", shown=field && field.isActiveAndEnabled, editable=field && field.IsInteractable(), focused=field && field.isFocused,
		invalid=tip && tip.color.r > tip.color.g, feedback=tip ? tip.text : "", x=bounds[0].x, y=bounds[0].y,
		width=bounds[2].x-bounds[0].x,height=bounds[2].y-bounds[0].y,rowHeight=top.rect.height,rowWidth=top.rect.width,
		listWidth=menu.customSettingContent.rect.width,open=menu.runSettingsScreen.activeInHierarchy
	});
}))()
