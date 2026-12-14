// recipe: console-layout
// args: mode=s
// serves: console-completion
// returns: ok, opened, promptBottom, controlTop, networkRight, launcherLeft, launcherRight, depthLeft, error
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
	var prompt = (UnityEngine.Rect)overlay.GetProperty("LastInputTextRect", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null, null);
	var camera = PlayerCamera.main;
	var scale = UnityEngine.Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
	var promptBottom = UnityEngine.Screen.height - prompt.yMax * scale;
	var controlTop = 0f;
	foreach (var control in new UnityEngine.Transform[] { camera.woundButton.transform, camera.craftButton.transform }) {
		if (!control.gameObject.activeInHierarchy) continue;
		((UnityEngine.RectTransform)control).GetWorldCorners(corners);
		controlTop = UnityEngine.Mathf.Max(controlTop, corners[1].y);
	}
	var ok = editor.IsOpen && hud == null && prompt.height > 0 && controlTop > 0 && promptBottom > controlTop;
	return System.Text.Json.JsonSerializer.Serialize(new { ok, opened = editor.IsOpen, promptBottom, controlTop });
}))()
