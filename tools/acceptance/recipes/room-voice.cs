// recipe: room-voice
// args: mode=s key=s
// serves: push-to-talk
// returns: ok, installed, focused, editing, opened, closed, live, sent, label, binding, row, value, stock, level, meter, streams, probe, error
// The instrument owns only the device and focus signal. Native capture, key dispatch,
// Opus, transport, Unity's audio thread and the room lifecycle run normally.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var key = {{s:key}};
	const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
		System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
	const string prefix = "CasualtiesUnknownOnline.GameAdapter.Acceptance.";
	const string assembly = ", CasualtiesUnknownOnline.Acceptance";
	const string action = "cuo:@room:PushToTalk";
	var fixture = System.Type.GetType(prefix + "VoiceFixture" + assembly);
	if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0 ||
		fixture == null || !(bool)fixture.GetProperty("Installed", any).GetValue(null))
		return "{\"ok\":false,\"error\":\"synthetic-input-required\"}";
	if (mode == "capture" || mode == "reset")
	{
		var owner = System.Type.GetType("CasualtiesUnknownOnline.LocalizationConfigEditor, CasualtiesUnknownOnline", true);
		var config = owner.GetField("_config", any).GetValue(CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(owner));
		var path = (string)config.GetType().GetProperty("ConfigFilePath").GetValue(config, null);
		var directory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
		if (!System.IO.File.Exists(System.IO.Path.Combine(directory, ".cuo-acceptance-config.json")))
			return "{\"ok\":false,\"error\":\"requires-backed-up-config\"}";
	}
	var input = System.Type.GetType(prefix + "VirtualInput" + assembly, true);
	if (mode == "focus" || mode == "blur")
	{
		if (mode == "focus" && !(bool)input.GetProperty("Installed", any).GetValue(null))
			input.GetMethod("Install", any).Invoke(null, new object[] { false });
		fixture.GetProperty("Focused", any).SetValue(null, mode == "focus");
	}
	if (mode == "fault" || mode == "healthy")
		fixture.GetProperty("Fault", any).SetValue(null, mode == "fault");
	if (mode == "press" || mode == "release")
		input.GetMethod(mode == "press" ? "PressKey" : "ReleaseKey", any)
			.Invoke(null, new object[] { (KeyCode)System.Enum.Parse(typeof(KeyCode), key) });
	if (mode == "open" && !SettingsMenu.instance && PreRunScript.instance)
		SettingsMenu.OpenMenu(PreRunScript.instance.mainCanvas.transform);
	var menu = SettingsMenu.instance;
	if (menu && mode == "tab") menu.SelectTab(Setting.SettingCategory.Input);
	if (menu && mode == "reset") menu.ResetToDefault();
	if (menu && mode == "close") menu.Close();
	var row = "";
	var value = "";
	if (menu && menu.buttons[(int)Setting.SettingCategory.Input].GetComponent<UnityEngine.UI.Image>().sprite == menu.buttonOpen)
	{
		var settings = Settings.GetAllSettings().FindAll(item => item.category == Setting.SettingCategory.Input);
		var rows = (System.Collections.Generic.List<GameObject>)typeof(SettingsMenu).GetField("spawnedSettings", any).GetValue(menu);
		var index = settings.FindIndex(item => item.name == action);
		if (rows != null && index >= 0 && index < rows.Count)
		{
			var item = rows[index].transform;
			row = item.GetChild(0).GetComponent<TMPro.TextMeshProUGUI>().text;
			var button = item.GetChild(1).GetComponent<UnityEngine.UI.Button>();
			if (mode == "capture") button.onClick.Invoke();
			value = button.GetComponentInChildren<TMPro.TextMeshProUGUI>().text;
		}
	}
	var type = typeof(CasualtiesUnknownOnline.Runtime.CuoBootstrap).Assembly.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.IRoomAudio", true);
	var audio = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(type);
	var editor = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession))
		as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	if (mode == "chat") editor.Open(true);
	if (mode == "endchat") editor.Close();
	System.Func<object, string, object> prop = (o, name) => o.GetType().GetProperty(name, any).GetValue(o);
	System.Func<object, string, object> field = (o, name) => o.GetType().GetField(name, any).GetValue(o);
	var capture = field(audio, "_capture");
	var hud = (TMPro.TextMeshProUGUI)field(field(audio, "_hud"), "_label");
	var speakers = (System.Collections.IDictionary)field(audio, "_speakers");
	object probe = null;
	if (mode == "wall" || mode == "clear" || mode == "water")
	{
		if (speakers.Count != 1 || !PlayerCamera.main || !PlayerCamera.main.body || !WorldGeneration.world)
			return "{\"ok\":false,\"error\":\"one-world-speaker-required\"}";
		var wall = GameObject.Find("CUO acceptance voice wall");
		if (wall) UnityEngine.Object.Destroy(wall);
		var anchors = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(
			type.Assembly.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery", true));
		foreach (var id in speakers.Keys)
		{
			var coords = new object[] { id, 0f, 0f };
			var anchor = type.Assembly.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery", true);
			if (!(bool)anchor.GetMethod("TryGetRemoteHeadPosition", any).Invoke(anchors, coords))
				return "{\"ok\":false,\"error\":\"no-head\"}";
			var remote = new Vector2((float)coords[1], (float)coords[2]);
			Vector2 local = PlayerCamera.main.body.limbs[0].transform.position;
			if (mode == "wall" && Mathf.Abs(remote.x - local.x) > 3f)
			{
				wall = new GameObject("CUO acceptance voice wall");
				wall.layer = LayerMask.NameToLayer("Ground");
				wall.transform.position = (local + remote) * 0.5f;
				wall.AddComponent<BoxCollider2D>().size = new Vector2(0.25f, 6f);
			}
			if (mode == "water")
			{
				var fluid = FluidManager.main;
				var from = fluid.GetLiquid(remote);
				var to = fluid.GetLiquid(local);
				var space = field(audio, "_space");
				System.Func<object> sample = () => space.GetType().GetMethod("Sample", any).Invoke(space, new object[] { id });
				try
				{
					var dry = sample();
					fluid.SetLiquid(remote, 1);
					var speakerWet = sample();
					fluid.SetLiquid(local, 1);
					var both = sample();
					fluid.SetLiquid(remote, from);
					var listenerWet = sample();
					probe = new { dry, speakerWet, listenerWet, both };
				}
				finally
				{
					fluid.SetLiquid(local, to);
					fluid.SetLiquid(remote, from);
				}
			}
			else probe = new { wall = wall != null, dx = remote.x - local.x, dy = remote.y - local.y };
		}
	}
	var level = -1f;
	if (mode == "level")
	{
		var window = GameObject.Find("CUO Online UI Window");
		var sliders = window ? window.GetComponentsInChildren<UnityEngine.UI.Slider>() : null;
		if (sliders == null || sliders.Length != 1 || sliders[0].maxValue != 1 ||
			!System.Array.Exists(window.GetComponentsInChildren<TMPro.TMP_Text>(), txt => txt.text == "Voice volume" || txt.text == "语音音量"))
			return "{\"ok\":false,\"error\":\"open-two-player-roster\"}";
		sliders[0].value = float.Parse(key, System.Globalization.CultureInfo.InvariantCulture);
		level = sliders[0].value;
	}
	if (mode == "measure" || mode == "wall" || mode == "clear") fixture.GetMethod("Measure", any).Invoke(null, null);
	var meter = fixture.GetField("Current", any).GetValue(null);
	var streams = new System.Collections.Generic.List<object>();
	foreach (var speaker in speakers.Values)
	{
		var mix = prop(speaker, "Mix");
		streams.Add(new {
			decoded = prop(speaker, "Decoded"), concealed = prop(speaker, "Concealed"),
			gain = prop(mix, "Gain"), pan = prop(mix, "Pan"), cutoff = prop(mix, "Cutoff"),
			reflections = prop(mix, "Reflections"), delay = prop(mix, "Delay")
		});
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, editing = editor.IsOpen, installed = input.GetProperty("Installed", any).GetValue(null),
		focused = fixture.GetProperty("Focused", any).GetValue(null), opened = fixture.GetProperty("Opened", any).GetValue(null),
		closed = fixture.GetProperty("Closed", any).GetValue(null), live = prop(capture, "Live"), sent = prop(capture, "Sent"),
		label = hud && hud.gameObject.activeInHierarchy ? hud.text : "", binding = KeyBinds.GetBindName(action), row, value,
		stock = Settings.settings.Exists(item => item.name.StartsWith("cuo:")), level, streams, probe,
		meter = meter == null ? null : new {
			blocks = field(meter, "Blocks"), channels = field(meter, "Channels"), quiet = field(meter, "Quiet"),
			left = field(meter, "Left"), right = field(meter, "Right")
		}
	});
}))()
