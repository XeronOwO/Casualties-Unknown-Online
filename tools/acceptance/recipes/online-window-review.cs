// recipe: online-window-review
// args: language=s
// serves: online-window-review, settings-page, worlds-page, host-crash-restart
// Read the existing window. A language switch is allowed only for an owned
// acceptance profile and only when the live editor points to that directory.
((System.Func<string>)(() => {
	var requested = {{s:language}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var ui = (CasualtiesUnknownOnline.Runtime.Session.Mods.IModUiControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Mods.IModUiControl));
	var root = System.Environment.GetEnvironmentVariable("CUO_CONFIG_ROOT");
	if (requested != "read" && locale.Language != requested) {
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
		var type = System.Type.GetType("CasualtiesUnknownOnline.LocalizationConfigEditor, CasualtiesUnknownOnline", true);
		var editor = services.GetService(type);
		var config = type.GetField("_config", flags).GetValue(editor);
		var file = (string)config.GetType().GetProperty("ConfigFilePath").GetValue(config, null);
		if (string.IsNullOrEmpty(root) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0
			|| !string.Equals(System.IO.Path.GetFullPath(root), System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file)), System.StringComparison.OrdinalIgnoreCase))
			return "{\"ok\":false,\"error\":\"requires-isolated-profile\"}";
		type.GetMethod("Set", flags).Invoke(editor, new object[] { requested });
	}
	var panel = UnityEngine.GameObject.Find("CUO Online UI Window");
	var names = new System.Collections.Generic.List<string>();
	var labels = new System.Collections.Generic.List<string>();
	var clipped = new System.Collections.Generic.List<string>();
	var overflow = 0;
	var clippedPage = new System.Collections.Generic.List<string>();
	var inputHints = 0;
	var cheats = new System.Collections.Generic.List<string>();
	var clippedCheats = new System.Collections.Generic.List<string>();
	var cheatLabels = new System.Collections.Generic.Dictionary<string, string>();
	foreach (var key in new string[]{"auto_hint","grant","revoke","whitelist","unwhitelist","granted_only","granted_whitelisted","whitelisted","neither","granted","ungranted"}) {
		cheatLabels[locale.T("admin.cheat." + key)] = key;
	}
	// Read active page labels, without the pooled controls, tab captions or the full geometry dump.
	var page = new System.Collections.Generic.List<string>();
	var retired = false;
	var ruleLabels = new System.Collections.Generic.HashSet<string>();
	foreach (var row in CasualtiesUnknownOnline.Runtime.Session.HostRules.HostRuleCensus.Rows) {
		ruleLabels.Add(locale.T(row.LabelKey));
	}
	var expectedRules = ruleLabels.Count;
	if (panel) {
		var tabs = panel.transform.Find("Tabs");
		var content = panel.transform.Find("Scroll/Viewport/Content");
		foreach (var text in panel.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
			if (!text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text.text)) continue;
			if (content && text.transform.IsChildOf(content)) {
				ruleLabels.Remove(text.text);
				retired |= text.text.Contains("not yet active") || text.text.Contains("暂未生效");
			}
			if (text.transform.IsChildOf(tabs)) {
				names.Add(text.text);
				if (text.isTextOverflowing) clipped.Add(text.text);
			} else {
				if (text.isTextOverflowing)
				{
					overflow++;
					if (content && text.transform.IsChildOf(content))
					{
						var field = text.GetComponentInParent<TMPro.TMP_InputField>();
						if (field && field.placeholder == text)
						{
							inputHints++;
						}
						else
						{
							clippedPage.Add(text.gameObject.name + "|" + text.text);
						}
					}
				}
				var caption = text.text.Split('|')[0].Trim();
				if (content && text.transform.IsChildOf(content) && cheatLabels.ContainsKey(caption)) {
					cheats.Add(cheatLabels[caption]);
					if (text.isTextOverflowing) clippedCheats.Add(cheatLabels[caption]);
				}
				if (content && text.transform.IsChildOf(content) && page.Count < 32)
					page.Add(text.text.Length <= 200 ? text.text : text.text.Substring(0, 200));
				if (labels.Count < 12) labels.Add(text.text.Length <= 70 ? text.text : text.text.Substring(0, 70));
			}
		}
	}
	var expected = new System.Collections.Generic.List<string>();
	foreach (var key in new string[]{"home","players","network","admin","worlds","preferences","mods"}) {
		if (key != "mods" || ui.Layouts.Count > 0) expected.Add(locale.T("tab." + key));
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, language = locale.Language, frame = Time.frameCount,
		visible = panel != null, mods = ui.Layouts.Count > 0, tabs = names, complete = string.Join("|", expected) == string.Join("|", names),
		clipped, overflow, labels, page, clippedPage, inputHints, cheats, clippedCheats, retired, expectedRules, displayedRules = expectedRules - ruleLabels.Count, width = Screen.width, height = Screen.height });
}))()
