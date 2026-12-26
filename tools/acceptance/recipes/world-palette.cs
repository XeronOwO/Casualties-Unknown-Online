// recipe: world-palette
// args: action=s choice=n
// serves: world-palette
// returns: ok, frame, language, choice, selected, expanded, clipped, unavailable, passes, rendered, saved, languageY, paletteY, languageOpen, languageIndex, enIndex, zhIndex, paired, error
// Drive the actual TMP dropdown in the isolated client. Never write the installed profile.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var choice = (int){{n:choice}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var root = System.Environment.GetEnvironmentVariable("CUO_CONFIG_ROOT");
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var type = typeof(CasualtiesUnknownOnline.Runtime.CuoBootstrap).Assembly.GetType("CasualtiesUnknownOnline.Runtime.Configuration.WorldPalettePreference", true);
	var pref = services.GetService(type);
	var current = type.GetProperty("Current", fields).GetValue(pref, null);
	var unavailable = (bool)type.GetProperty("Unavailable", fields).GetValue(pref, null);
	var editor = System.Type.GetType("CasualtiesUnknownOnline.LocalizationConfigEditor, CasualtiesUnknownOnline", true);
	var config = editor.GetField("_config", fields).GetValue(services.GetService(editor));
	var file = (string)config.GetType().GetProperty("ConfigFilePath").GetValue(config, null);
	if (string.IsNullOrEmpty(root) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0
		|| !string.Equals(System.IO.Path.GetFullPath(root), System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file)), System.StringComparison.OrdinalIgnoreCase))
		return "{\"ok\":false,\"error\":\"requires-isolated-profile\"}";
	var window = GameObject.Find("CUO Online UI Window");
	TMPro.TMP_Dropdown picker = null;
	TMPro.TMP_Dropdown language = null;
	var en = -1;
	var zh = -1;
	for (var i = 0; i < locale.SupportedLanguages.Count; i++) {
		if (locale.SupportedLanguages[i] == "en") en = i;
		if (locale.SupportedLanguages[i] == "zh") zh = i;
	}
	var hasLanguage = false;
	var hasVision = false;
	if (window) {
		foreach (var field in window.GetComponentsInChildren<TMPro.TMP_Dropdown>()) {
			if (en >= 0 && zh >= 0 && field.options.Count == locale.SupportedLanguages.Count
				&& field.options[en].text == "English") language = field;
			if (field.options.Count == 3 && field.options[0].text == locale.T("prefs.palette_original")
				&& field.options[1].text == locale.T("prefs.palette_violet") && field.options[2].text == locale.T("prefs.palette_teal")) picker = field;
		}
		foreach (var heading in window.GetComponentsInChildren<TMPro.TMP_Text>()) {
			hasLanguage |= heading.text == locale.T("prefs.language");
			hasVision |= heading.text == locale.T("prefs.vision");
		}
	}
	var target = action.StartsWith("language-") ? language : picker;
	if (action == "open" || action == "choose" || action == "language-open" || action == "language-choose") {
		if (!target || !target.IsInteractable() || choice < 0 || choice >= target.options.Count)
			return "{\"ok\":false,\"error\":\"no-enabled-picker\"}";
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
	int passes = 0;
	bool rendered = false;
	var featureType = System.Type.GetType("FullScreenPassRendererFeature, Unity.RenderPipelines.Universal.Runtime", true);
	foreach (var feature in UnityEngine.Resources.FindObjectsOfTypeAll(featureType)) {
		if (feature.name != "CUO world colours") continue;
		passes++;
		var pass = feature.GetType().GetField("m_FullScreenPass", fields).GetValue(feature);
		if (pass != null) rendered = pass.GetType().GetField("m_CopiedColor", fields).GetValue(pass) != null;
	}
	var saved = System.Array.IndexOf(System.IO.File.ReadAllLines(file), "WorldPalette = " + current) >= 0;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, frame = Time.frameCount, language = locale.Language,
		languageY = language ? language.transform.position.y : -1f, paletteY = picker ? picker.transform.position.y : -1f,
		languageOpen = language && language.IsExpanded, languageIndex = language ? language.value : -1, enIndex = en, zhIndex = zh,
		paired = language && picker && hasLanguage && hasVision && !language.captionText.isTextOverflowing
			&& language.transform.position.y > picker.transform.position.y && picker.captionText.text == picker.options[picker.value].text,
		choice = System.Convert.ToInt32(current), selected = picker ? picker.value : -1, expanded = picker && picker.IsExpanded,
		clipped = picker && picker.captionText.isTextOverflowing, unavailable, passes, rendered, saved });
}))()
