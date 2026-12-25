// recipe: world-commands
// args: mode=s x=n y=n
// serves: world-commands
// All keyboard and pointer actions stay on the owned pair. The clipboard sink is in Acceptance.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var x = (int){{n:x}};
	var y = (int){{n:y}};
	var game = WorldGeneration.world;
	var camera = PlayerCamera.main;
	if (!game || !camera || !camera.body || !game.worldExists) return "{\"ok\":false,\"error\":\"missing-world\"}";
	if (mode == "pool")
	{
		var category = "";
		var expected = int.MaxValue;
		foreach (var entry in ItemLootPool.pool)
		{
			if (entry.Value.Count < 2 || entry.Value.Count > expected || string.IsNullOrWhiteSpace(entry.Key) || entry.Key.Contains(" ")) continue;
			if (entry.Value.Count == expected && string.CompareOrdinal(entry.Key, category) >= 0) continue;
			category = entry.Key;
			expected = entry.Value.Count;
		}
		if (category == "") return "{\"ok\":false,\"error\":\"no-eligible-category\"}";
		var poolRows = new System.Collections.Generic.List<object>();
		foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
		{
			if (!ItemLootPool.pool[category].Contains(item.id)) continue;
			var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			var physics = item.GetComponent<UnityEngine.Rigidbody2D>();
			if (identity == null || identity.Id == 0 || physics == null) continue;
			poolRows.Add(new {id=identity.Id.ToString(),name=item.id,gravity=physics.gravityScale,px=item.transform.position.x,py=item.transform.position.y});
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,category,expected,rows=poolRows});
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var runtime = typeof(CasualtiesUnknownOnline.Runtime.CuoBootstrap).Assembly;
	var access = services.GetService(runtime.GetType("CasualtiesUnknownOnline.Runtime.GameAdapter.ICommandBlockAccess", true));
	var editor = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession));
	var app = System.Type.GetType("CasualtiesUnknownOnline.PluginHost, CasualtiesUnknownOnline", true);
	var vi = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput, CasualtiesUnknownOnline.Acceptance", true);
	var capture = vi.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.WorldDebugInput", true);
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags functions = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	object Field(object obj, string name) => obj?.GetType().GetField(name, fields)?.GetValue(obj)
		?? throw new System.InvalidOperationException("world-commands missing " + name);
	void InputAction(string name, params object[] args) => vi.GetMethod(name, functions).Invoke(null, args);
	// Plugin.Awake marks the host HideAndDontSave, so a scene search excludes it.
	var hosts = UnityEngine.Resources.FindObjectsOfTypeAll(app);
	if (hosts.Length != 1) return "{\"ok\":false,\"error\":\"host-count-" + hosts.Length + "\"}";
	var ui = Field(hosts[0], "_onlineUi");
	var hud = Field(ui, "_worldDebug");
	var keys = Field(hud, "_keys");
	var position = camera.body.transform.position;
	if (mode == "stage") {
		var found = false;
		// At the top of the layer the camera is clamped a long way below the landing pod.
		// Check both actual pointer locations inside the visible area, away from the console.
		var view = Camera.main;
		var middle = view.ViewportToWorldPoint(new Vector3(0.5f, 0.55f, 0));
		for (int radius = 0; radius < 13 && !found; radius++) {
			for (int dy = radius; dy >= -radius && !found; dy--) {
				for (int dx = -radius; dx <= radius; dx++) {
					if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius) continue;
					x = Mathf.FloorToInt(middle.x) - 1 + dx;
					y = Mathf.FloorToInt(middle.y) - 1 + dy;
					if (Mathf.Abs(position.x-x-1.5f) < 4.5f && Mathf.Abs(position.y-y-1f) < 3.5f) continue;
					var low = view.WorldToViewportPoint(new Vector3(x+0.25f, y+0.75f, 0));
					var high = view.WorldToViewportPoint(new Vector3(x+2.25f, y+1.75f, 0));
					if (low.x < 0.20f || low.y < 0.32f || high.x > 0.80f || high.y > 0.77f) continue;
					if (x < -game.halfWidth || y < -game.halfHeight || x+2 >= game.halfWidth || y+1 >= game.halfHeight) continue;
					found = true;
					for (int a = 0; a < 3; a++) {
						for (int b = 0; b < 2; b++) {
							if (game.GetBlock(new Vector2Int(x+a+(int)game.halfWidth,y+b+(int)game.halfHeight)) != 0) found = false;
						}
					}
					if (found) break;
				}
			}
		}
		if (!found) return System.Text.Json.JsonSerializer.Serialize(new {ok=false,error="no-empty-area",px=position.x,py=position.y,mx=middle.x,my=middle.y});
	}
	if (mode == "install") InputAction("InstallWorldDebugInput", hud);
	if (mode == "down") InputAction("PressKey", KeyCode.F3);
	if (mode == "copy") InputAction("PressKey", KeyCode.C);
	if (mode == "release") {
		InputAction("ReleaseKey", KeyCode.C);
		InputAction("ReleaseKey", KeyCode.F3);
	}
	if (mode == "first" || mode == "second" || mode == "aim") {
		var offset = mode == "second";
		InputAction("AimAtWorld", (float)x+(offset?2.25f:0.25f), (float)y+(offset?1.75f:0.75f));
		if (mode == "first") {
			editor.Open();
			editor.SetInput("/fillbg ");
		}
		if (offset) editor.InsertText(" ");
	}
	if (mode == "block") editor.InsertText(" casualties_unknown:gla");
	if (mode == "submit") editor.SubmitOrClose();
	if (mode == "stop") {
		editor.Close();
		InputAction("Uninstall");
	}
	var held = (bool)Field(keys, "_armed");
	var visible = (bool)keys.GetType().GetProperty("Visible", fields).GetValue(keys);
	var copied = (string)capture.GetProperty("Copied", functions).GetValue(null);
	var rows = editor.DisplaySuggestions;
	int Read(int cx,int cy,bool bg) => (int)(ushort)access.GetType().GetMethod("Read", fields)
		.Invoke(access, new object[]{cx+(int)game.halfWidth, cy+(int)game.halfHeight, bg});
	var front = new System.Collections.Generic.List<int>();
	var back = new System.Collections.Generic.List<int>();
	for(int dy=0;dy<2;dy++) {
		for(int dx=0;dx<3;dx++) {
			front.Add(Read(x+dx,y+dy,false));
			back.Add(Read(x+dx,y+dy,true));
		}
	}
	var screen = Camera.main.ScreenToWorldPoint(UnityEngine.Input.mousePosition);
	var f3 = false;
	if (Settings.settings != null) foreach(var setting in Settings.settings) {
		if (setting is SettingKeybind key && key.value == KeyCode.F3) f3 = true;
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,x,y,front,back,held,visible,copied,frame=Time.frameCount,
		ready=(bool)Field(hud,"_canDraw"),craftKey=KeyBinds.GetBind("craft").ToString(),craft=camera.craftingPanel && camera.craftingPanel.activeSelf,f3,
		px=position.x,py=position.y,cx=screen.x,cy=screen.y,col=x+(int)game.halfWidth,row=y+(int)game.halfHeight,
		input=editor.Input,first=rows.Count==0?"":rows[0].Text});
}))()
