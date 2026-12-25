// recipe: mp3-player
// args: mode=s
// serves: mp3-player
// returns: ok, item, before, charge, menu, title, sharing, stop, progress, playing, time, length, audio, layout, active, id, samples, rendered, frame, volume
// The owned test world gets a silent MPEG fixture. It never enumerates the user's personal library.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var profile = System.Environment.GetEnvironmentVariable("CUO_CONFIG_ROOT");
	if (string.IsNullOrEmpty(profile) || !System.IO.Path.IsPathRooted(profile)
		|| System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0)
		return "{\"ok\":false,\"error\":\"no-owned-profile\"}";
	var camera = PlayerCamera.main;
	var body = camera.body;
	var root = System.IO.Path.Combine(profile, "mp3-fixture");
	var leaf = "CUO silent timing check.mp3";
	var path = System.IO.Path.Combine(root, leaf);
	const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
	Item player = null;
	for (var i = 0; i < body.slots.Length; i++)
	{
		var held = body.GetItem(i);
		if (held != null && held.id == "mp3player") player = held;
	}
	var before = player == null ? 0f : player.condition;
	if (mode == "open")
	{
		if (player == null) return "{\"ok\":false,\"error\":\"no-mp3-in-inventory\"}";
		if (MP3Menu.dropdownList == null)
		{
			MP3Menu.dropdownList = new System.Collections.Generic.List<TMPro.TMP_Dropdown.OptionData>();
			MP3Menu.clips = new System.Collections.Generic.List<AudioClip>();
		}
		if (MP3Menu.dropdownList.Count > 0 && MP3Menu.dropdownList[0].text != leaf)
			return "{\"ok\":false,\"error\":\"unexpected-catalogue\"}";
		player.condition = 1f;
		player.battery.batteryType = "mediumbattery";
		player.battery.maxCharge = 100f;
		before = player.condition;
		body.UseItem(player);
	}
	var menu = camera.mainCanvas.GetComponentInChildren<MP3Menu>();
	if (mode == "load" && menu != null && MP3Menu.dropdownList.Count == 0)
	{
		menu.dropdown.ClearOptions();
		System.IO.Directory.CreateDirectory(root);
		// 32 kHz mono MPEG-1 Layer III frames, zero side information and no sample data.
		var empty = new byte[576 * 1500];
		for (var i = 0; i < empty.Length; i += 576)
		{
			empty[i] = 255; empty[i + 1] = 251; empty[i + 2] = 152; empty[i + 3] = 192;
		}
		if (!System.IO.File.Exists(path))
		{
			using (var stream = System.IO.File.Open(path, System.IO.FileMode.CreateNew))
				stream.Write(empty, 0, empty.Length);
		}
		var loader = typeof(MP3Menu).GetMethod("LoadAllMusic", any);
		menu.StartCoroutine((System.Collections.IEnumerator)loader.Invoke(menu, new object[] { root }));
	}
	UnityEngine.UI.Button share = null;
	UnityEngine.UI.Button stop = null;
	var layout = "";
	var rendered = false;
	var title = "";
	if (menu != null)
	{
		foreach (var button in menu.GetComponentsInChildren<UnityEngine.UI.Button>(true))
		{
			var label = button.GetComponentInChildren<TMPro.TMP_Text>(true);
			var rt = (RectTransform)button.transform;
			layout += " " + button.name + ":" + rt.anchoredPosition + "/" + rt.rect.size + "/" + (label == null ? "-" : label.text);
			for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++) layout += ":" + button.onClick.GetPersistentMethodName(i);
			if (button.name == "CUO MP3 Share")
			{
				share = button;
				rendered = label != null && label.textInfo.characterCount > 0 && !label.isTextOverflowing;
			}
			if (button.name == "CUO MP3 Stop" && button.gameObject.activeInHierarchy) stop = button;
		}
		if (menu.dropdown.options.Count > 0 && menu.dropdown.options[0].text == leaf)
		{
			menu.dropdown.value = 0;
			menu.dropdown.RefreshShownValue();
			title = menu.dropdown.options[0].text;
		}
		if (mode == "share" && share != null && share.interactable && title == leaf) share.onClick.Invoke();
		if (mode == "stop" && stop != null) stop.onClick.Invoke();
		if (mode == "close") menu.Exit();
	}
	var gate = System.Type.GetType("CasualtiesUnknownOnline.Music.MusicGate, CasualtiesUnknownOnline.Music", true);
	var mod = gate.GetProperty("Mod", any).GetValue(null, null);
	if (mod == null) return "{\"ok\":false,\"error\":\"MP3-mod-not-bound\"}";
	var room = mod.GetType().GetProperty("Room", any).GetValue(mod, null);
	if (room == null) return "{\"ok\":false,\"error\":\"missing-room\"}";
	var state = room.GetType();
	var active = (bool)state.GetProperty("Active", any).GetValue(room, null);
	var playing = (bool)state.GetProperty("Playing", any).GetValue(room, null);
	var id = (string)state.GetProperty("CurrentId", any).GetValue(room, null);
	var progress = (int)state.GetProperty("Percent", any).GetValue(room, null);
	var source = MusicManager.main.GetComponent<AudioSource>();
	var audio = source.clip != null && source.isPlaying;
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, item=player != null, before, charge=player == null ? 0f : player.condition,
		menu=menu != null, title, rendered, frame=Time.frameCount, volume=source.volume, sharing=share != null && share.interactable, stop=stop != null, progress, playing, active, id=id ?? "", layout,
		time=audio ? source.time : 0f, length=audio ? source.clip.length : 0f, samples=audio ? source.timeSamples : 0, audio });
}))()
