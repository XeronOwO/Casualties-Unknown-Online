// recipe: console-layout
// args: mode=s
// serves: console-completion
// returns: ok, opened, promptBottom, controlTop, networkRight, launcherLeft, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var editor = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	if (mode == "close") {
		editor.Close();
		return System.Text.Json.JsonSerializer.Serialize(new { ok = !editor.IsOpen });
	}
	var overlay = System.Type.GetType("CasualtiesUnknownOnline.CommandConsoleOverlay, CasualtiesUnknownOnline", true);
	var prompt = (UnityEngine.Rect)overlay.GetProperty("LastInputTextRect", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null, null);
	var camera = PlayerCamera.main;
	var scale = UnityEngine.Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
	var promptBottom = UnityEngine.Screen.height - prompt.yMax * scale;
	var corners = new UnityEngine.Vector3[4];
	var controlTop = 0f;
	foreach (var control in new UnityEngine.Transform[] { camera.woundButton.transform, camera.craftButton.transform }) {
		if (!control.gameObject.activeInHierarchy) continue;
		((UnityEngine.RectTransform)control).GetWorldCorners(corners);
		controlTop = UnityEngine.Mathf.Max(controlTop, corners[1].y);
	}
	var hud = UnityEngine.GameObject.Find("Network HUD");
	var launcher = UnityEngine.GameObject.Find("CUO Online UI Launcher");
	if (hud == null || launcher == null || prompt.height <= 0f) return "{\"ok\":false,\"error\":\"waiting-for-layout\"}";
	((UnityEngine.RectTransform)hud.transform).GetWorldCorners(corners);
	var networkRight = corners[2].x;
	((UnityEngine.RectTransform)launcher.transform).GetWorldCorners(corners);
	var launcherLeft = corners[0].x;
	var ok = editor.IsOpen && controlTop > 0 && promptBottom > controlTop && networkRight < launcherLeft && networkRight > UnityEngine.Screen.width / 2f;
	return System.Text.Json.JsonSerializer.Serialize(new { ok, opened = editor.IsOpen, promptBottom, controlTop, networkRight, launcherLeft });
}))()
