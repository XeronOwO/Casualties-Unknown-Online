// recipe: player-color-picker
// args: scroll=n
// serves: player-color-picker
// returns: ok, frame, ready, open, stored, remote, rendered, current, preset, presetHex, random, hex, frameBox, field, hue, step, rgb, value, clipped, visible
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var session = (CasualtiesUnknownOnline.Runtime.Session.SessionService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.SessionService));
	var type = System.Type.GetType("CasualtiesUnknownOnline.PlayerColorConfigEditor, CasualtiesUnknownOnline", true);
	var stored = (string)type.GetProperty("StoredHex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(services.GetService(type));
	var remote = "";
	var memberName = "";
	foreach (var member in session.Members) {
		if (member.SteamId != session.LocalSteamId && member.SelectedColor.HasValue) {
			var color = member.SelectedColor.Value;
			memberName = member.DisplayName;
			remote = CasualtiesUnknownOnline.Runtime.OnlineUi.PlayerColorValue.FromNetColorRgba(color).ToHexString();
		}
	}
	var rendered = false;
	var window = GameObject.Find("CUO Online UI Window");
	var scroll = window != null ? window.transform.Find("Scroll")?.GetComponent<UnityEngine.UI.ScrollRect>() : null;
	var fills = new System.Collections.Generic.List<RectTransform>();
	var hex = "";
	var picker = GameObject.Find("CUO Color Picker");
	var panel = picker != null ? picker.transform.Find("Color Panel") : null;
	var rgb = new System.Collections.Generic.List<string>();
	var value = "";
	var clipped = false;
	RectTransform random = null;
	if (scroll != null && scroll.content != null) {
		if ({{n:scroll}} != 0) {
			scroll.StopMovement();
			scroll.verticalNormalizedPosition = 0f;
		}
		foreach (var image in scroll.content.GetComponentsInChildren<UnityEngine.UI.Image>()) {
			if (image.name == "Swatch Fill") fills.Add(image.rectTransform);
		}
		foreach (var text in scroll.content.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
			if (text.text == locale.T("prefs.player_color_random")) {
				random = text.rectTransform;
				clipped |= text.isTextOverflowing;
			}
			if (remote.Length >= 7 && memberName.Length > 0 && text.text.Contains(memberName) && text.text.IndexOf("<color=" + remote + (remote.Length == 7 ? "FF" : "") + ">", System.StringComparison.OrdinalIgnoreCase) >= 0)
				rendered = true;
		}
		foreach (var input in scroll.content.GetComponentsInChildren<TMPro.TMP_InputField>())
			if (input.text.StartsWith("#")) hex = input.text;
	}
	if (panel) {
		foreach (var t in panel.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
			clipped |= t.isTextOverflowing;
			if (t.name == "Hex") value = t.text;
			if (t.name == "R" || t.name == "G" || t.name == "B") rgb.Add(t.text);
		}
	}
	System.Func<Transform,float[]> box = tr => {
		if (tr == null) return new float[0];
		var rect = (RectTransform)tr;
		var c = new Vector3[4];
		rect.GetWorldCorners(c);
		var mid = rect.TransformPoint(rect.rect.center);
		return new[] { mid.x, mid.y, c[2].x - c[0].x, c[2].y - c[0].y };
	};
	var ready = random != null && fills.Count >= 9;
	var current = ready ? fills[fills.Count - 9] : null;
	var preset = ready ? fills[fills.Count - 8] : null;
	System.Func<RectTransform,bool> visible = rect => rect != null && scroll.viewport.rect.Contains(scroll.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.center)));
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame = Time.frameCount, ready, open = panel != null, stored, remote, rendered,
		current = box(current), preset = box(preset), presetHex = CasualtiesUnknownOnline.Runtime.OnlineUi.PlayerColorResolver.PaletteValues[0].ToHexString(), random = box(random), hex,
		frameBox = box(panel), field = box(panel?.Find("Saturation and brightness")),
		hue = box(panel?.Find("Hue")), step = box(panel?.Find("R up")), rgb, value, clipped,
		visible = visible(current) && visible(preset) && visible(random)
	});
}))()
