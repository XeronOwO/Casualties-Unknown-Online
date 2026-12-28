// recipe: pinyin-setting
// args: action=s
// serves: settings-page
// returns: ok, installed, visible, enabled, saved, separate, label, nativeOpen, reset
// Inspect the standalone entry without loading the optional assembly into an installation that lacks it.
((System.Func<string>)(() => {
	var action = {{s:action}};
	System.Type type = null;
	foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
	{
		if (assembly.GetName().Name == "CasualtiesUnknownOnline.PinyinSearch.Core")
		{
			type = assembly.GetType("CasualtiesUnknownOnline.PinyinSearch.Core.PinyinSearchConfig");
			break;
		}
	}
	if (type == null) return "{\"ok\":true,\"installed\":false}";
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
	var entry = type.GetProperty("Entry", flags).GetValue(null, null);
	if (entry == null) return "{\"ok\":false,\"error\":\"unbound-entry\"}";
	var file = entry.GetType().GetProperty("ConfigFile").GetValue(entry, null);
	var path = (string)file.GetType().GetProperty("ConfigFilePath").GetValue(file, null);
	var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
	var separate = System.IO.Path.GetFileName(path) == "CasualtiesUnknownOnline.PinyinSearch.cfg"
		&& System.IO.File.Exists(System.IO.Path.Combine(directory, "CasualtiesUnknownOnline.cfg"))
		&& !System.IO.File.Exists(System.IO.Path.Combine(directory, "CasualtiesUnknownOnline.Mods", "mod.cuo.pinyinsearch.cfg"));
	var protectedClient = separate && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") >= 0
		&& System.IO.File.Exists(System.IO.Path.Combine(directory, ".cuo-acceptance-config.json"));
	if (action != "read" && !protectedClient) return "{\"ok\":false,\"error\":\"unprotected-editor\"}";
	var reset = false;
	if (action == "open-native")
	{
		if (SettingsMenu.instance || !PauseHandler.main) return "{\"ok\":false,\"error\":\"unexpected-settings-menu\"}";
		SettingsMenu.OpenMenu(PauseHandler.main.transform);
	}
	if (action == "reset-native" && SettingsMenu.instance)
	{
		var original = Settings.settings;
		var menu = SettingsMenu.instance;
		try
		{
			menu.SelectTab(Setting.SettingCategory.Game);
			menu.ResetToDefault();
			reset = !object.ReferenceEquals(original, Settings.settings) && !PlayerCamera.clearerRecipes;
		}
		finally
		{
			Settings.settings = original;
			Settings.ApplyAll();
			UnityEngine.Object.Destroy(menu.gameObject);
		}
	}
	var nativeOpen = SettingsMenu.instance != null && SettingsMenu.instance.content.childCount > 0;
	var enabled = (bool)type.GetProperty("IsEnabled", flags).GetValue(null, null);
	var window = GameObject.Find("CUO Online UI Window");
	var label = "";
	UnityEngine.UI.Toggle target = null;
	if (window)
	{
		foreach (var toggle in window.GetComponentsInChildren<UnityEngine.UI.Toggle>())
		{
			foreach (var caption in toggle.transform.parent.GetComponentsInChildren<TMPro.TMP_Text>())
			{
				if (caption.text == "Search by pinyin" || caption.text == "拼音搜索")
				{
					label = caption.text;
					target = toggle;
				}
			}
		}
	}
	var saved = false;
	foreach (var line in System.IO.File.ReadAllLines(path))
	{
		if (string.Equals(line, "Enabled = " + enabled, System.StringComparison.OrdinalIgnoreCase)) saved = true;
	}
	var visible = target && target.IsInteractable() && target.isOn == enabled;
	if (action == "toggle")
	{
		if (!visible) return "{\"ok\":false,\"error\":\"hidden-editor\"}";
		target.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, installed = true, visible, enabled, saved, separate, label, nativeOpen, reset });
}))()
