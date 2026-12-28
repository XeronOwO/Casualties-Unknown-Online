// recipe: mp3-player
// args: mode=s song=s
// serves: mp3-player
// returns: ok, item, before, charge, menu, title, buttons, play, playing, time, length, audio, layout, id, samples, frame, volume, gain, count, cached, pages, initial, offset, first, stalls, buffered
// The owned test world gets a silent MPEG fixture. It never enumerates the user's personal library.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var saves = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
	if (string.IsNullOrEmpty(saves) || !System.IO.Path.IsPathRooted(saves)
		|| System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0)
		return "{\"ok\":false,\"error\":\"no-owned-profile\"}";
	var camera = PlayerCamera.main;
	var body = camera.body;
	var root = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(saves)), "mp3-fixture-" + System.Diagnostics.Process.GetCurrentProcess().Id);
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
		if (System.IO.Directory.Exists(root)) return "{\"ok\":false,\"error\":\"fixture-already-exists\"}";
		System.IO.Directory.CreateDirectory(root);
		// 32 kHz mono MPEG-1 Layer III frames, zero side information and no sample data.
		var empty = new byte[576 * 1500];
		for (var i = 0; i < empty.Length; i += 576)
		{
			empty[i] = 255; empty[i + 1] = 251; empty[i + 2] = 152; empty[i + 3] = 192;
		}
		using (var stream = System.IO.File.Open(path, System.IO.FileMode.CreateNew))
		{
			stream.Write(empty, 0, empty.Length);
		}
		var loader = typeof(MP3Menu).GetMethod("LoadAllMusic", any);
		menu.StartCoroutine((System.Collections.IEnumerator)loader.Invoke(menu, new object[] { root }));
	}
	if (MP3Menu.dropdownList != null && MP3Menu.dropdownList.Count == 1 && MP3Menu.dropdownList[0].text == leaf
		&& System.IO.File.Exists(path))
	{
		System.IO.File.Delete(path);
		System.IO.Directory.Delete(root);
	}
	UnityEngine.UI.Button play = null;
    var layout = "";
    var buttons = 0;
    var title = "";
    if (menu != null)
    {
        foreach (var button in menu.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            if (!button.gameObject.activeInHierarchy) continue;
            buttons++;
            var rt = (RectTransform)button.transform;
            layout += " " + button.name + ":" + rt.anchoredPosition + "/" + rt.rect.size;
            for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                var method = button.onClick.GetPersistentMethodName(i);
                layout += ":" + method;
                if (button.onClick.GetPersistentTarget(i) == menu && method == "Play") play = button;
            }
        }
        if (menu.dropdown.options.Count > 0 && menu.dropdown.options[0].text == leaf)
        {
            menu.dropdown.value = 0;
            menu.dropdown.RefreshShownValue();
            title = menu.dropdown.options[0].text;
        }
        if (mode == "play" && play != null && play.interactable && title == leaf) play.onClick.Invoke();
        if (mode == "close") menu.Exit();
    }
    var gate = System.Type.GetType("CasualtiesUnknownOnline.Music.MusicGate, CasualtiesUnknownOnline.Music", true);
	var mod = gate.GetProperty("Mod", any).GetValue(null, null);
	if (mod == null) return "{\"ok\":false,\"error\":\"MP3-mod-not-bound\"}";
	var room = mod.GetType().GetProperty("Room", any).GetValue(mod, null);
	if (room == null) return "{\"ok\":false,\"error\":\"missing-room\"}";
	var devices = (System.Collections.IDictionary)room.GetType().GetProperty("Devices", any).GetValue(room, null);
    var query = {{s:song}};
    var identity = "";
    var playing = false;
    var cached = 0;
    var pages = 0;
    var initial = 0;
    var first = -1;
    var stalls = 0;
    var offset = -1d;
    var position = 0d;
    var length = 0d;
    var buffered = 0d;
    var gain = 0f;
    AudioSource source = null;
    foreach (System.Collections.DictionaryEntry pair in devices)
    {
        var track = pair.Value;
        var type = track.GetType();
        var key = (string)type.GetProperty("Id", any).GetValue(track, null);
        if (mode == "play" && !(bool)type.GetProperty("Local", any).GetValue(track, null)) continue;
        if (query.Length > 0 && key != query) continue;
        identity = key;
        playing = (bool)type.GetProperty("Playing", any).GetValue(track, null);
        cached = (int)type.GetProperty("Cached", any).GetValue(track, null);
        pages = (int)type.GetProperty("Pages", any).GetValue(track, null);
        initial = (int)type.GetProperty("CachedAtStart", any).GetValue(track, null);
        offset = (double)type.GetProperty("FirstOffset", any).GetValue(track, null);
        stalls = (int)type.GetProperty("Stalls", any).GetValue(track, null);
        var output = type.GetProperty("Output", any).GetValue(track, null);
        var binding = output.GetType();
        source = (AudioSource)binding.GetProperty("Source", any).GetValue(output, null);
        first = (int)binding.GetProperty("FirstWrite", any).GetValue(output, null);
        position = (double)binding.GetProperty("Position", any).GetValue(output, null);
        length = (double)binding.GetProperty("Duration", any).GetValue(output, null);
        gain = (float)binding.GetProperty("Gain", any).GetValue(output, null);
        buffered = (double)binding.GetProperty("BufferedUntil", any).GetValue(output, null);
    }
    if ((mode == "far" || mode == "near") && source != null)
    {
        var at = source.transform.position + Vector3.right * (mode == "far" ? 22f : 0.5f);
        body.rb.simulated = false;
        body.transform.position = at;
        body.rb.position = at;
        body.rb.velocity = Vector2.zero;
        if (mode == "near") body.rb.simulated = true;
    }
    var audio = source != null && source.clip != null && source.isPlaying;
    return System.Text.Json.JsonSerializer.Serialize(new { ok=true, item=player != null, before, charge=player == null ? 0f : player.condition,
        menu=menu != null, title, buttons, play=play != null && play.interactable, frame=Time.frameCount, volume=audio ? source.volume : 0f,
        gain, count=devices.Count, cached, pages, initial, offset, first, stalls, buffered, playing, id=identity, layout,
        time=position, length=length, samples=audio ? source.timeSamples : 0, audio });
}))()
