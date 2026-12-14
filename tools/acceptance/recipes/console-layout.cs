// recipe: console-layout
// args: mode=s
// serves: console-completion
// returns: ok, opened, promptBottom, controlTop, networkRight, launcherLeft, launcherRight, depthLeft, input, cursor, focused, ime, composition, candidateX, candidateY, left, right, top, bottom, scale, language, labels, descriptions, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var editor = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	if (mode == "close") {
		editor.Close();
		return System.Text.Json.JsonSerializer.Serialize(new { ok = !editor.IsOpen });
	}
	var corners = new UnityEngine.Vector3[4];
	var hud = UnityEngine.GameObject.Find("Network HUD");
	if (mode == "hud") {
		var launcher = UnityEngine.GameObject.Find("CUO Online UI Launcher");
		var depth = PlayerCamera.main.depthLine.GetComponentInChildren<TMPro.TextMeshProUGUI>();
		if (hud == null || launcher == null || depth == null) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "waiting-for-HUD", hud = hud != null, launcher = launcher != null, depth = depth != null });
		((UnityEngine.RectTransform)hud.transform).GetWorldCorners(corners);
		var networkRight = corners[2].x;
		((UnityEngine.RectTransform)launcher.transform).GetWorldCorners(corners);
		var launcherLeft = corners[0].x;
		var launcherRight = corners[2].x;
		var depthLeft = depth.transform.TransformPoint(depth.textBounds.min).x;
		var clear = !editor.IsOpen && networkRight < launcherLeft && networkRight > UnityEngine.Screen.width / 2f && launcherRight < depthLeft && depth.textBounds.size.x > 0;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = clear, networkRight, launcherLeft, launcherRight, depthLeft });
	}
	var overlay = System.Type.GetType("CasualtiesUnknownOnline.CommandConsoleOverlay, CasualtiesUnknownOnline", true);
	if (mode == "hints") {
		var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
		var flags = System.Reflection.BindingFlags.NonPublic;
		var contextType = overlay.Assembly.GetType("CasualtiesUnknownOnline.OnlineUiContext", true);
		var context = System.Activator.CreateInstance(contextType, true);
		contextType.GetField("Localization", flags | System.Reflection.BindingFlags.Instance).SetValue(context, locale);
		var describe = overlay.Assembly.GetType("CasualtiesUnknownOnline.CommandSuggestionHintText", true).GetMethod("Of", flags | System.Reflection.BindingFlags.Static);
		var labels = new System.Collections.Generic.List<string>();
		var descriptions = new System.Collections.Generic.List<string>();
		foreach (var row in editor.DisplaySuggestions) {
			labels.Add(row.DisplayText ?? row.Text);
			descriptions.Add((string)describe.Invoke(null, new object[] { context, row }));
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = editor.IsOpen, language = locale.Language, labels, descriptions });
	}
	var prompt = (UnityEngine.Rect)overlay.GetProperty("LastInputTextRect", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null, null);
	var scale = UnityEngine.Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
	var candidate = UnityEngine.Input.compositionCursorPos;
	if (mode == "input") {
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, opened = editor.IsOpen, input = editor.Input, cursor = editor.Cursor, focused = UnityEngine.Application.isFocused,
			ime = UnityEngine.Input.imeCompositionMode.ToString(), composition = UnityEngine.Input.compositionString,
			candidateX = candidate.x, candidateY = candidate.y, scale,
			left = prompt.xMin * scale, right = prompt.xMax * scale, top = prompt.yMin * scale, bottom = prompt.yMax * scale
		});
	}
	var camera = PlayerCamera.main;
	var promptBottom = UnityEngine.Screen.height - prompt.yMax * scale;
	var controlTop = 0f;
	foreach (var control in new UnityEngine.Transform[] { camera.woundButton.transform, camera.craftButton.transform }) {
		if (!control.gameObject.activeInHierarchy) continue;
		((UnityEngine.RectTransform)control).GetWorldCorners(corners);
		controlTop = UnityEngine.Mathf.Max(controlTop, corners[1].y);
	}
	var bottom = prompt.yMax * scale;
	var anchored = candidate.x >= prompt.xMin * scale && candidate.x <= prompt.xMax * scale && UnityEngine.Mathf.Abs(candidate.y - bottom) <= 1f;
	var ok = editor.IsOpen && hud == null && prompt.height > 0 && controlTop > 0 && promptBottom > controlTop && anchored;
	return System.Text.Json.JsonSerializer.Serialize(new { ok, opened = editor.IsOpen, promptBottom, controlTop, bottom, candidateX = candidate.x, candidateY = candidate.y });
}))()
