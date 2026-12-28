// recipe: native-mod-settings
// args: action=s
// serves: settings-page, mod-startup
// returns: startups, notices, ok, open, ready, active, tab, entries, editors, websites, icons, startups, notices, query, detail, empty, scroll, fits, focused, reset, warning
((System.Func<string>)(() => {
	var action = {{s:action}};
	if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0)
		return "{\"ok\":false,\"error\":\"requires-acceptance\"}";
	if (action == "open" && !SettingsMenu.instance)
	{
		if (PreRunScript.instance) SettingsMenu.OpenMenu(PreRunScript.instance.mainCanvas.transform);
		else if (PauseHandler.main) SettingsMenu.OpenMenu(PauseHandler.main.transform);
	}
	var menu = SettingsMenu.instance;
	if (!menu) return "{\"ok\":true,\"open\":false,\"ready\":false}";
	var panel = menu.buttons[0].transform.parent;
	var tab = panel.Find("CUO Mods Tab");
	var root = panel.Find("CUO Mods");
	var field = root ? root.Find("Search bar/Mod search")?.GetComponent<TMPro.TMP_InputField>() : null;
	var list = root ? root.Find("Mods scroll/Viewport/Catalog") : null;
	var scroll = root ? root.Find("Mods scroll")?.GetComponent<UnityEngine.UI.ScrollRect>() : null;
	var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
	if (action == "mods" && tab) tab.GetComponent<UnityEngine.UI.Button>().OnPointerClick(pointer);
	if (action == "stock") menu.buttons[0].OnPointerClick(pointer);
	if (root && root.gameObject.activeInHierarchy)
	{
		if (action.StartsWith("find-"))
		{
			field.ActivateInputField();
			field.text = action.Substring(5);
		}
		if (action == "clear") root.Find("Search bar/Clear").GetComponent<UnityEngine.UI.Button>().OnPointerClick(pointer);
		if (action == "back") root.Find("Back to list").GetComponent<UnityEngine.UI.Button>().OnPointerClick(pointer);
		if (action == "bottom") scroll.verticalNormalizedPosition = 0;
		if (action == "top") scroll.verticalNormalizedPosition = 1;
		if (action.StartsWith("edit-"))
		{
			var control = list.Find("Mod " + action.Substring(5) + "/Configure");
			if (!control) return "{\"ok\":false,\"error\":\"no-editor\"}";
			control.GetComponent<UnityEngine.UI.Button>().OnPointerClick(pointer);
		}
		if (action == "preview")
		{
			const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
			var assembly = typeof(CasualtiesUnknownOnline.Runtime.CuoBootstrap).Assembly;
			var surface = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(assembly.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.IModSettingsSurface", true));
			var pane = surface.GetType().GetField("_content", flags).GetValue(surface);
			var siteType = assembly.GetType("CasualtiesUnknownOnline.Runtime.OnlineUi.ModWebsite", true);
			var site = siteType.GetMethod("Parse", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
				.Invoke(null, new object[] { "https://preview.invalid:8443/releases/manual?edition=extended&channel=preview" });
			var listing = System.Activator.CreateInstance(assembly.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.ModListing", true),
				new object[] { "preview.catalog", "A very long mod title with punctuation, spaces and a final unbroken word ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789",
				"A long description can wrap across multiple lines without colliding with actions or neighbouring rows. <b>Metadata stays plain text.</b>",
				assembly, null, site, false, false });
			field.text = "preview.catalog";
			foreach (Transform item in list)
			{
				if (item.name == "Empty") item.gameObject.SetActive(false);
			}
			pane.GetType().GetMethod("AddRow", flags).Invoke(pane, new object[] { listing, 0f, false });
		}
		if (action.StartsWith("switch-") || action.StartsWith("submit-"))
		{
			var control = list.Find("Mod " + action.Substring(7) + "/Startup");
			if (!control || !control.gameObject.activeInHierarchy) return "{\"ok\":false,\"error\":\"no-switch\"}";
			var button = control.GetComponent<UnityEngine.UI.Button>();
			var type = System.Type.GetType("CasualtiesUnknownOnline.LocalizationConfigEditor, CasualtiesUnknownOnline", true);
			var editor = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(type);
			var config = type.GetField("_config", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(editor);
			var path = (string)config.GetType().GetProperty("ConfigFilePath").GetValue(config, null);
			if (!System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), ".cuo-acceptance-config.json")))
				return "{\"ok\":false,\"error\":\"unprotected-config\"}";
			if (action.StartsWith("switch-")) button.OnPointerClick(pointer);
			else
			{
				button.Select();
				button.OnSubmit(new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current));
			}
		}
		if (action == "capture-startup")
		{
			var folder = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
			if (string.IsNullOrEmpty(folder) || !System.IO.Path.IsPathRooted(folder)) return "{\"ok\":false,\"error\":\"no-isolation\"}";
			var file = "startup-" + System.Diagnostics.Process.GetCurrentProcess().Id + "-" + Time.frameCount + ".png";
			ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(folder)), file));
		}
		if (action == "prompt" || action == "routes")
		{
			var provider = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
			var assembly = typeof(CasualtiesUnknownOnline.Runtime.CuoBootstrap).Assembly;
			var surface = provider.GetService(assembly.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.IModSettingsSurface", true));
			const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
			var pane = surface.GetType().GetField("_content", flags).GetValue(surface);
			var page = pane.GetType().GetField("_page", flags).GetValue(pane);
			var sites = page.GetType().GetField("_trusted", flags).GetValue(page);
			var saved = sites.GetType().GetProperty("Value");
			var value = (string)saved.GetValue(sites, null);
			var file = sites.GetType().GetProperty("ConfigFile").GetValue(sites, null);
			var path = (string)file.GetType().GetProperty("ConfigFilePath").GetValue(file, null);
			if (!System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), ".cuo-acceptance-config.json")))
				return "{\"ok\":false,\"error\":\"unprotected-config\"}";
			var widgets = pane.GetType().GetField("_ui", flags).GetValue(pane);
			var promptType = pane.GetType().Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.OnlineUi.ModLinkPrompt", true);
			var websiteType = assembly.GetType("CasualtiesUnknownOnline.Runtime.OnlineUi.ModWebsite", true);
			var parse = websiteType.GetMethod("Parse", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
			var events = new System.Collections.Generic.List<string>();
			System.Action<string> visit = url => events.Add("open=" + url);
			System.Action<string> copy = url => events.Add("copy=" + url);
			var prompt = System.Activator.CreateInstance(promptType, flags, null, new object[] { panel, page, widgets, visit, copy }, null);
			var request = promptType.GetMethod("Request", flags);
			var address = "https://preview.invalid:8443/releases/manual?edition=extended&channel=preview";
			var site = parse.Invoke(null, new object[] { address });
			if (action == "prompt")
			{
				request.Invoke(prompt, new object[] { site });
			}
			else
			{
				try
				{
					saved.SetValue(sites, "", null);
					foreach (var choice in new[] { "no", "yes", "copy", "trust" })
					{
						request.Invoke(prompt, new object[] { site });
						var cover = panel.GetChild(panel.childCount - 1);
						var control = cover.Find("Frame/Prompt/" + choice);
						if (!control || cover.name != "External website") return "{\"ok\":false,\"error\":\"missing-choice\"}";
						control.GetComponent<UnityEngine.UI.Button>().OnPointerClick(pointer);
						if (cover.gameObject.activeSelf) return "{\"ok\":false,\"error\":\"choice-left-dialog-open\"}";
						events.Add("closed=" + choice);
					}
					request.Invoke(prompt, new object[] { parse.Invoke(null, new object[] { "https://preview.invalid:8443/another" }) });
					request.Invoke(prompt, new object[] { parse.Invoke(null, new object[] { "https://github.com/example/project" }) });
					var approved = (string)saved.GetValue(sites, null);
					var sequence = string.Join("|", events);
					return System.Text.Json.JsonSerializer.Serialize(new { ok = approved == "preview.invalid:8443" &&
						sequence == "closed=no|open=" + address + "|closed=yes|copy=" + address + "|closed=copy|open=" + address
							+ "|closed=trust|open=https://preview.invalid:8443/another|open=https://github.com/example/project", sequence });
				}
				finally
				{
					promptType.GetMethod("Close", flags).Invoke(prompt, null);
					saved.SetValue(sites, value, null);
				}
			}
		}
		if (action == "cancel") panel.Find("External website/Frame/Prompt/no").GetComponent<UnityEngine.UI.Button>().OnPointerClick(pointer);
	}
	if (action == "close") menu.Close();
	Canvas.ForceUpdateCanvases();
	var entries = new System.Collections.Generic.List<string>();
	var startups = new System.Collections.Generic.Dictionary<string,string>();
	var notices = new System.Collections.Generic.Dictionary<string,string>();
	var editors = new System.Collections.Generic.List<string>();
	var websites = new System.Collections.Generic.List<string>();
	var icons = new System.Collections.Generic.List<string>();
	var fits = true;
	if (list && list.gameObject.activeInHierarchy)
	{
		foreach (Transform row in list)
		{
			if (!row.gameObject.activeInHierarchy || !row.name.StartsWith("Mod ")) continue;
			var id = row.name.Substring(4);
			entries.Add(id);
			if (row.Find("Startup")) startups[id] = row.Find("Startup").GetComponentInChildren<TMPro.TMP_Text>().text;
			if (row.Find("Startup notice")) notices[id] = row.Find("Startup notice").GetComponent<TMPro.TMP_Text>().text;
			if (row.Find("Configure")) editors.Add(id);
			if (row.Find("Website")) websites.Add(id);
			var image = row.Find("Icon")?.GetComponent<UnityEngine.UI.RawImage>();
			if (image && image.texture) icons.Add(id + "/" + image.texture.width);
			foreach (var label in row.GetComponentsInChildren<TMPro.TMP_Text>())
			{
				if (label.text == "") continue;
				label.ForceMeshUpdate();
				if (label.isTextOverflowing || label.isTextTruncated || label.preferredHeight > label.rectTransform.rect.height + 2) fits = false;
			}
		}
	}
	var settings = root ? root.Find("Mods scroll/Viewport/Local settings") : null;
	var warning = panel.Find("External website");
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, open = true, ready = tab != null, active = root && root.gameObject.activeInHierarchy,
		tab = tab ? tab.GetComponentInChildren<TMPro.TMP_Text>().text : "", entries, editors, websites, icons, startups, notices,
		query = field ? field.text : "", detail = settings && settings.gameObject.activeInHierarchy,
		empty = list && list.Find("Empty") && list.Find("Empty").gameObject.activeInHierarchy,
		scroll = scroll && scroll.content ? scroll.content.anchoredPosition.y : 0, fits,
		focused = field && field.isFocused, reset = panel.Find("Reset") && panel.Find("Reset").gameObject.activeInHierarchy,
		warning = warning && warning.gameObject.activeInHierarchy
	});
}))()
