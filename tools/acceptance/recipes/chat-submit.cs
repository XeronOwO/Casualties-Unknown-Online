// recipe: chat-submit
// args: prefix=s target=s body=s
// returns: ok, completed, addressed, submitted, closed
// Complete the partial address or use the public line already typed into the overlay.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var editor = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	var prefix = {{s:prefix}};
	var target = {{s:target}};
	var body = {{s:body}};
	if (editor == null || !editor.IsOpen) { return "{\"ok\":false}"; }
	try {
		var completed = target.Length == 0;
		var addressed = completed && editor.Input == body;
		if (!completed && editor.Input == prefix + target.Substring(0, target.Length - 1)) {
			foreach (var row in editor.DisplaySuggestions) {
				if (row.Text == target) { completed = editor.AcceptSuggestion(row); break; }
			}
			editor.InsertText(" " + body);
			var hint = editor.Hint;
			addressed = hint != null && hint.Key == "console.hint.private_to" && editor.Input == prefix + target + " " + body;
		}
		var submitted = completed && addressed && editor.SubmitOrClose() && editor.IsOpen && editor.Input.Length == 0;
		var closed = submitted && editor.SubmitOrClose() && !editor.IsOpen;
		return "{\"ok\":true,\"completed\":" + (completed ? "true" : "false") + ",\"addressed\":" + (addressed ? "true" : "false")
			+ ",\"submitted\":" + (submitted ? "true" : "false") + ",\"closed\":" + (closed ? "true" : "false") + "}";
	} finally {
		if (editor.IsOpen) { editor.Close(); }
	}
}))()
