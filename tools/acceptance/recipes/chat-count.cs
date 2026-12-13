// recipe: chat-count
// args: body=s author=s recipient=s key=s
// returns: ok, matches, routed, visible, labelled, recalled
// Inspect only the fixture's marker. A wrong route or a duplicate must be distinguishable from no delivery.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var chat = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Chat.IChatControl)) as CasualtiesUnknownOnline.Runtime.Session.Chat.IChatControl;
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	var editor = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession;
	if (chat == null || control == null || editor == null) { return "{\"ok\":false}"; }
	var body = {{s:body}};
	var author = {{s:author}};
	var recipient = {{s:recipient}};
	var key = {{s:key}};
	var matches = 0;
	var routed = 0;
	var visible = 0;
	var labelled = 0;
	var recalled = 0;
	foreach (var line in chat.Recent) {
		if (line.Text != body) { continue; }
		matches++;
		if (line.SenderSteamId.ToString() == author && line.RecipientSteamId.ToString() == recipient) { routed++; }
	}
	foreach (var line in control.Lines) {
		if (!line.Text.Contains(body)) { continue; }
		visible++;
		if (line.Key == key && line.Args != null && line.Args.Count > 0 && line.Args[line.Args.Count - 1] == body) { labelled++; }
	}
	foreach (var input in editor.History) { if (input.Contains(body)) { recalled++; } }
	return "{\"ok\":true,\"matches\":" + matches + ",\"routed\":" + routed + ",\"visible\":" + visible + ",\"labelled\":" + labelled + ",\"recalled\":" + recalled + "}";
}))()
