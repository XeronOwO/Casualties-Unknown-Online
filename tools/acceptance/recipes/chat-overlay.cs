// recipe: chat-overlay
// args: mode=s body=s sent=s
// serves: two-member-private-chat
// returns: ok, ageMs, alpha, recent, recalled, command, restored, measured, labelled, offset, unread, lastHeight, arrived, draft, present, name, refused
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = {{s:body}};
	var sent = {{s:sent}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var editor = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	if (mode == "close") {
		editor.Close();
		return System.Text.Json.JsonSerializer.Serialize(new { ok = !editor.IsOpen });
	}
	if (mode == "peer") {
		var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl)) as CasualtiesUnknownOnline.Runtime.Session.ISessionControl;
		var name = "";
		var present = false;
		foreach (var member in session.Members) {
			if (member.SteamId.ToString() == sent && member.Handshaken) { name = member.DisplayName.Trim(); present = true; }
		}
		foreach (var other in session.Members) {
			if (other.SteamId.ToString() != sent && other.Handshaken && string.Equals(other.DisplayName.Trim(), name, System.StringComparison.OrdinalIgnoreCase)) { name = ""; break; }
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, present, name });
	}
	// Use the overlay attached to this editor, including its own measured row heights and key bindings.
	const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags statics = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var type = System.Type.GetType("CasualtiesUnknownOnline.CommandConsoleOverlay, CasualtiesUnknownOnline", true);
	var closed = editor.GetType().GetField("Closed", instance).GetValue(editor) as System.Delegate;
	object overlay = null;
	if (closed != null) {
		foreach (var listener in closed.GetInvocationList()) {
			if (type.IsInstanceOfType(listener.Target)) { overlay = listener.Target; }
		}
	}
	if (overlay == null) { return "{\"ok\":false}"; }
	var lines = control.Lines;
	if (mode == "fade") {
		var hold = (System.TimeSpan)type.GetField("Hold", statics).GetValue(null);
		var fade = (System.TimeSpan)type.GetField("Fade", statics).GetValue(null);
		var now = System.DateTime.UtcNow;
		var visible = CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleNotificationPolicy.Recent(lines, now, hold, fade, 5);
		foreach (var line in lines) {
			if (line.Key != "console.chat.incoming" || !line.Text.Contains(body)) { continue; }
			var age = now - new System.DateTime(line.CreatedAtUtcTicks, System.DateTimeKind.Utc);
			var alpha = CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleFadePolicy.ComputeAlpha(age, hold, fade);
			var recent = false;
			foreach (var row in visible) { if (object.ReferenceEquals(row, line)) { recent = true; } }
			return System.Text.Json.JsonSerializer.Serialize(new { ok = !editor.IsOpen, ageMs = age.TotalMilliseconds, alpha, recent });
		}
		return "{\"ok\":false}";
	}
	if (!editor.IsOpen) { return "{\"ok\":false}"; }
	var key = new System.Action<object, UnityEngine.KeyCode, bool>((target, code, ctrl) => {
		var evt = new UnityEngine.Event { type = UnityEngine.EventType.KeyDown, keyCode = code, control = ctrl };
		target.GetType().GetMethod("HandleKey", instance).Invoke(target, new object[] { evt });
	});
	if (mode == "offline") {
		var input = "/msg " + sent + " " + body;
		var before = lines.Count > 0 ? lines[lines.Count - 1] : null;
		if (editor.Input != input) { return "{\"ok\":false}"; }
		key(overlay, UnityEngine.KeyCode.Return, false);
		var after = control.Lines;
		var refused = after.Count > 0 && !object.ReferenceEquals(before, after[after.Count - 1]) && after[after.Count - 1].Key == "console.chat.unavailable";
		var draft = editor.IsOpen && editor.Input == input && editor.Cursor == input.Length;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, refused, draft });
	}
	if (mode == "recall") {
		var draft = editor.Input;
		editor.SetCursor(2);
		key(overlay, UnityEngine.KeyCode.UpArrow, false);
		var recalled = editor.Input == sent;
		key(overlay, UnityEngine.KeyCode.DownArrow, false);
		var restored = editor.Input == draft && editor.Cursor == 2;
		key(overlay, UnityEngine.KeyCode.UpArrow, true);
		var command = editor.Input == "/help";
		key(overlay, UnityEngine.KeyCode.DownArrow, true);
		restored = restored && editor.Input == draft && editor.Cursor == 2;
		// Fill the scrollback without adding anything to the sender's input history.
		var filled = control.TryExecute("/help") && control.TryExecute("/help");
		return System.Text.Json.JsonSerializer.Serialize(new { ok = filled, recalled, command, restored });
	}
	var scroll = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleScrollback)type.GetField("_chat", instance).GetValue(overlay);
	var labels = (System.Collections.Generic.List<string>)type.GetField("_labels", instance).GetValue(overlay);
	var heights = (System.Collections.Generic.List<float>)type.GetField("_heights", instance).GetValue(overlay);
	var page = (float)type.GetField("_pageHeight", instance).GetValue(overlay);
	var total = (float)type.GetField("_historyHeight", instance).GetValue(overlay);
	var measured = page > 24 && total > page && lines.Count > 0 && heights.Count == lines.Count && object.ReferenceEquals(type.GetField("_latest", instance).GetValue(overlay), lines[lines.Count - 1]);
	var labelled = 0;
	foreach (var label in labels) { if (label.Contains(body)) { labelled++; } }
	if (mode == "up" && measured) { key(overlay, UnityEngine.KeyCode.PageUp, false); }
	if (mode == "down") {
		key(overlay, UnityEngine.KeyCode.PageDown, false);
		key(overlay, UnityEngine.KeyCode.PageDown, false);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, measured, labelled, offset = scroll.Offset, unread = scroll.Unread,
		lastHeight = measured ? heights[heights.Count - 1] : 0f, arrived = measured && labels[labels.Count - 1].Contains(sent), draft = editor.Input == "草稿 text" && editor.Cursor == 2 });
}))()
