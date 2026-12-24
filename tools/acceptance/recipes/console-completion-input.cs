// recipe: console-completion-input
// args: action=s
// serves: console-completion
// returns: ok, frame, input, total, first, visible, active, item, selected, error
// Queue input for OnGUI. The returned snapshot predates the gesture. A later read sees the rendered menu.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var editor = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession));
	if (editor == null || !editor.IsOpen) { return "{\"ok\":false,\"error\":\"console-closed\"}"; }
	const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic;
	var menu = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleCompletionMenu)editor.GetType().GetField("_menu", hidden | System.Reflection.BindingFlags.Instance).GetValue(editor);
	if (action != "read") {
		var evt = new UnityEngine.Event();
		if (action == "wheel") {
			var overlay = System.Type.GetType("CasualtiesUnknownOnline.CommandConsoleOverlay, CasualtiesUnknownOnline", true);
			var rect = (UnityEngine.Rect)overlay.GetProperty("LastSuggestionRect", hidden | System.Reflection.BindingFlags.Static).GetValue(null, null);
			if (menu.Visible < 1 || rect.height <= 0) { return "{\"ok\":false,\"error\":\"no-visible-list\"}"; }
			var scale = UnityEngine.Mathf.Min(UnityEngine.Screen.width / 1280f, UnityEngine.Screen.height / 720f);
			evt.type = UnityEngine.EventType.ScrollWheel;
			evt.mousePosition = new UnityEngine.Vector2(rect.center.x, rect.yMax - rect.height / (2f * menu.Visible)) * scale;
			evt.delta = new UnityEngine.Vector2(0f, menu.Rows.Count);
		} else {
			evt.type = UnityEngine.EventType.KeyDown;
			if (action == "up") { evt.keyCode = UnityEngine.KeyCode.UpArrow; }
			else if (action == "down") { evt.keyCode = UnityEngine.KeyCode.DownArrow; }
			else if (action == "tab") { evt.keyCode = UnityEngine.KeyCode.Tab; }
			else { return "{\"ok\":false,\"error\":\"bad-action\"}"; }
		}
		typeof(UnityEngine.Event).GetMethod("QueueEvent", hidden | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { evt });
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame = UnityEngine.Time.frameCount, input = editor.Input, total = menu.Rows.Count, first = menu.First,
		visible = menu.Visible, active = menu.Active, item = menu.Active < 0 ? "" : menu.Rows[menu.Active].Text, selected = editor.SelectedSuggestionIndex
	});
}))()
