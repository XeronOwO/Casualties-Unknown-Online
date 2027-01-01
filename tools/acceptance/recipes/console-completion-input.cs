// recipe: console-completion-input
// args: action=s
// serves: console-completion
// returns: ok, syntax, usageVisible, input, total, first, visible, active, item, selected, renderedRows, accepted, consumed, transcriptUnchanged, error
// Invoke the pointer and key handlers that the overlay's OnGUI path uses, using the rendered suggestion bounds.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var editor = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	if (editor == null || !editor.IsOpen) { return "{\"ok\":false,\"error\":\"console-closed\"}"; }
	const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var overlayType = System.Type.GetType("CasualtiesUnknownOnline.CommandConsoleOverlay, CasualtiesUnknownOnline", true);
	var closed = editor.GetType().GetField("Closed", instance).GetValue(editor) as System.Delegate;
	object overlay = null;
	if (closed != null) {
		foreach (var listener in closed.GetInvocationList()) {
			if (overlayType.IsInstanceOfType(listener.Target)) { overlay = listener.Target; }
		}
	}
	if (overlay == null) { return "{\"ok\":false,\"error\":\"overlay-not-found\"}"; }
	var menu = editor.ShowMenu(7);
	var rect = (UnityEngine.Rect)overlayType.GetProperty("LastSuggestionRect", statics).GetValue(null, null);
	var scrollback = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleScrollback)overlayType.GetField("_chat", instance).GetValue(overlay);
	var transcriptOffset = scrollback.Offset;
	var accepted = "";
	var consumed = false;
	if (action == "wheel") {
		if (menu.Visible < 1 || rect.height < menu.Visible * 24f) { return "{\"ok\":false,\"error\":\"suggestion-bounds-not-rendered\"}"; }
		var evt = new UnityEngine.Event { type = UnityEngine.EventType.ScrollWheel,
			mousePosition = new UnityEngine.Vector2(rect.center.x, rect.yMax - 12f), delta = new UnityEngine.Vector2(0f, 1f) };
		for (var i = 0; i < menu.Rows.Count - menu.Visible; i++) {
			menu = editor.ShowMenu(7);
			evt.type = UnityEngine.EventType.ScrollWheel;
			overlayType.GetMethod("HandleSuggestionPointer", instance).Invoke(overlay, new object[] { menu, rect, evt, false });
			if (evt.type != UnityEngine.EventType.Used) { return "{\"ok\":false,\"error\":\"wheel-not-consumed\"}"; }
			consumed = true;
		}
	} else if (action == "up" || action == "down" || action == "tab") {
		var code = action == "up" ? UnityEngine.KeyCode.UpArrow : action == "down" ? UnityEngine.KeyCode.DownArrow : UnityEngine.KeyCode.Tab;
		var evt = new UnityEngine.Event { type = UnityEngine.EventType.KeyDown, keyCode = code };
		var handled = overlayType.GetMethod("HandleKey", instance).Invoke(overlay, new object[] { evt });
		consumed = (bool)handled && evt.type == UnityEngine.EventType.Used;
		if (action == "tab") { accepted = editor.Input; }
	} else if (action == "state" || action == "contents") {
		editor.InsertText(action == "state" ? "{Condition:0.5f,Li" : "[{LiquidId:'water',Amount:250f}],Fav");
	} else if (action != "read") {
		return "{\"ok\":false,\"error\":\"bad-action\"}";
	}
	menu = editor.ShowMenu(7);
	var usage = (UnityEngine.Rect)overlayType.GetProperty("LastUsageRect", statics).GetValue(null, null);
	var prompt = (UnityEngine.Rect)overlayType.GetProperty("LastInputTextRect", statics).GetValue(null, null);
	var hint = editor.Hint;
	var syntax = hint != null && hint.Key == "console.hint.usage" ? hint.Args[0].ToString() : "";
	var usageVisible = usage.height > 0f && usage.y >= 0f && usage.yMax <= (rect.height > 0f ? rect.y : prompt.y);
	return System.Text.Json.JsonSerializer.Serialize(new {
		syntax, usageVisible,
		ok = true, input = editor.Input, total = menu.Rows.Count, first = menu.First, visible = menu.Visible,
		active = menu.Active, item = menu.Active < 0 ? "" : menu.Rows[menu.Active].Text, selected = editor.SelectedSuggestionIndex,
		renderedRows = UnityEngine.Mathf.RoundToInt(rect.height / 24f), accepted, consumed,
		transcriptUnchanged = transcriptOffset == scrollback.Offset
	});
}))()
