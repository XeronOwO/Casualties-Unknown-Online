// recipe: character-entry
// args: mode=s
// serves: guest-character-opening
// returns: ok, frames, portraits, visible, selected, back, open, presets, custom, caption, title, missing, enabled, startX, startY, hover, tipBottom
// Sample the first three distinct frames of the native screen, including the opening click.
((System.Func<string>)(() => {
	var menu = PreRunScript.instance;
	var mode = {{s:mode}};
	if (!menu || menu.charImages.Count == 0) return "{\"ok\":false}";
	var screen = menu.runSettingsScreen;
	var portrait = menu.charImages[0].gameObject;
	var page = portrait.transform;
	while (page.parent && page.parent != screen.transform) page = page.parent;
	const string key = "CUO.Acceptance.CharacterEntry";
	var domain = System.AppDomain.CurrentDomain;
	var counts = domain.GetData(key) as int[] ?? new int[2];
	if (mode == "watch") {
		domain.SetData(key, counts = new int[2]);
		var last = -1;
		var deadline = Time.realtimeSinceStartup + 20f;
		Canvas.WillRenderCanvases sample = null;
		sample = () => {
			if (!menu || Time.realtimeSinceStartup > deadline || domain.GetData(key) != counts) {
				Canvas.willRenderCanvases -= sample;
				return;
			}
			if (!screen.activeInHierarchy || Time.frameCount == last) return;
			last = Time.frameCount;
			if (portrait.activeInHierarchy) counts[1]++;
			if (++counts[0] == 3) Canvas.willRenderCanvases -= sample;
		};
		Canvas.willRenderCanvases += sample;
	}
	var caption = "";
	var title = "";
	var missing = "";
	var enabled = false;
	var startX = 0;
	var startY = 0;
	foreach (var button in page.GetComponentsInChildren<UnityEngine.UI.Button>(true)) {
		for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++) {
			var method = button.onClick.GetPersistentMethodName(i);
			if (button.onClick.GetPersistentTarget(i) == page.gameObject && method == "SetActive") {
				enabled = button.IsInteractable();
			}
			if (button.onClick.GetPersistentTarget(i) != menu || method != "StartRun") continue;
			var label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
			var tip = button.GetComponent<UITooltip>();
			caption = label ? label.text : "";
			title = tip ? tip.tipName : "";
			missing = tip ? tip.tipDesc : "";
			var rect = (RectTransform)button.transform;
			var center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
			startX = Mathf.RoundToInt(center.x);
			startY = Mathf.RoundToInt(center.y);
		}
	}
	var dark = GlobalDark.main;
	var hover = dark && dark.tooltipRect.gameObject.activeInHierarchy && dark.tooltipNameObj.text == title && dark.tooltipDescObj.text == missing;
	var corners = new Vector3[4];
	if (hover) dark.hoverDescriptionBackground.GetWorldCorners(corners);
	var back = false;
	if (mode == "back") {
		foreach (var button in page.GetComponentsInChildren<UnityEngine.UI.Button>()) {
			for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++) {
				if (button.onClick.GetPersistentTarget(i) == page.gameObject &&
					button.onClick.GetPersistentMethodName(i) == "SetActive" && button.IsInteractable()) {
					button.onClick.Invoke();
					back = true;
					break;
				}
			}
			if (back) break;
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frames = counts[0], portraits = counts[1], visible = portrait.activeInHierarchy, caption, title, missing, enabled, startX, startY, hover, tipBottom = corners[0].y,
		selected = PreRunScript.characterSelected, back, open = screen.activeInHierarchy,
		presets = menu.presetsMenu.gameObject.activeInHierarchy, custom = menu.customSettingsMenu.gameObject.activeInHierarchy
	});
}))()
