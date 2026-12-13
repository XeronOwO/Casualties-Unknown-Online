// recipe: console-run
// args: line=s
// returns: ok, accepted, lines, last, key, error
//
// Submits one line through the console's own service — the same `ICommandControl.TryExecute` the overlay's Enter key calls —
// and answers whether it was accepted and what the console's own buffer says afterwards. The row about the console's
// completion needs this to prove two things without guessing: an unknown word is refused by the console rather than throwing,
// and a known command's answer lands in the very buffer the panel shows.
//
// Read-only in effect: it runs exactly what a player's Enter runs.
((System.Func<string>)(() => {
	var line = {{s:line}} ?? "";
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	var accepted = false;
	var error = "";
	try { accepted = control.TryExecute(line); }
	catch (System.Exception thrown) { error = thrown.GetType().Name + ": " + thrown.Message; }
	var lines = control.Lines.Count;
	var last = lines == 0 ? null : control.Lines[lines - 1];
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, accepted, lines, last = last?.Text ?? "", key = last?.Key ?? "", error });
}))()
