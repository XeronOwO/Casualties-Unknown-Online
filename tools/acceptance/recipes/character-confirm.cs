// recipe: character-confirm
// args: choice=n
// Choose on a visible native portrait and confirm with its native Start button.
// A negative choice keeps the visible selection. Never writes the selected index.
((System.Func<string>)(() => {
	var menu = PreRunScript.instance;
	var screen = menu != null && menu.runSettingsScreen != null && menu.runSettingsScreen.activeInHierarchy;
	var firstPortraitActive = menu != null && menu.charImages.Count > 0 && menu.charImages[0] != null && menu.charImages[0].gameObject.activeInHierarchy;
	var warning = menu != null && menu.contentWarning != null && menu.contentWarning.activeSelf;
	var reading = new {
		ok = true,
		visible = menu != null && screen && firstPortraitActive && !warning && !ScrollableText.textExists,
		confirmed = false,
		hasMenu = menu != null,
		menuId = menu == null ? 0 : menu.GetInstanceID(),
		screen,
		portrait = firstPortraitActive,
		warning,
		textOpen = ScrollableText.textExists,
		selected = PreRunScript.characterSelected,
		portraitCount = menu == null ? 0 : menu.charImages.Count
	};
	if (!reading.visible) {
		return System.Text.Json.JsonSerializer.Serialize(reading);
	}
	var choice = (int){{n:choice}};
	if (choice >= 0) {
		if (choice >= menu.charImages.Count) return "{\"ok\":false,\"error\":\"unknown-character\"}";
		var portrait = menu.charImages[choice].GetComponent<UnityEngine.UI.Button>();
		if (!portrait || !portrait.isActiveAndEnabled || !portrait.IsInteractable()) {
			return "{\"ok\":false,\"error\":\"portrait-unavailable\"}";
		}
		portrait.onClick.Invoke();
		if (PreRunScript.characterSelected != choice) return "{\"ok\":false,\"error\":\"portrait-ignored\"}";
	}
	foreach (var button in menu.runSettingsScreen.GetComponentsInChildren<UnityEngine.UI.Button>()) {
		if (!button.isActiveAndEnabled || !button.IsInteractable()) continue;
		for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++) {
			if (button.onClick.GetPersistentTarget(i) == menu && button.onClick.GetPersistentMethodName(i) == "StartRun") {
				button.onClick.Invoke();
				return System.Text.Json.JsonSerializer.Serialize(new { ok = true, confirmed = true, visible = true, selected = PreRunScript.characterSelected });
			}
		}
	}
	return "{\"ok\":false,\"error\":\"no-visible-start\"}";
}))()
