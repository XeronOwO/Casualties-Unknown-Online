// recipe: console-registry
// args: none
// returns: ok, commands, lines, names, language, description, help, expectedRefusal, nbt, canGive, examples, speaker, last, key, lastKind, heals, healText, healKind, actor
// Check the permission-filtered service used by the overlay, including an actual item-state completion.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var source = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandCompletionSource)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandCompletionSource;
	var console = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)) as CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl;
	var locale = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)) as CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService;
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl)) as CasualtiesUnknownOnline.Runtime.Session.ISessionControl;
	var last = console.Lines.Count == 0 ? null : console.Lines[console.Lines.Count - 1];
	var heals = 0;
	var healText = "";
	var healKind = "";
	foreach (var entry in console.Lines) {
		if (entry.Key == "heal.answer.reset_applied") {
			heals++;
			healText = entry.Text;
			healKind = entry.Kind.ToString();
		}
	}
	var names = new System.Collections.Generic.List<string>();
	foreach (var command in source.Commands) names.Add(command.Name);
	var examples = new System.Collections.Generic.List<string>();
	foreach (var name in new string[] { "examplehost", "exampleecho", "exampleweight", "exampledress", "machineuse" }) {
		if (!names.Contains(name)) continue;
		var key = (name == "machineuse" ? "cuo.example.machine" : "cuo.example") + ".cmd." + name + ".desc";
		var text = locale.T(key);
		foreach (var suggestion in source.Suggest("/" + name)) {
			if (suggestion.Text == name && suggestion.Description == text && text != key && !string.IsNullOrEmpty(text)) examples.Add(text);
		}
	}
	var description = "";
	foreach (var suggestion in source.Suggest("/hel")) {
		if (suggestion.Text == "help") description = suggestion.Description;
	}
	var nbt = false;
	foreach (var suggestion in source.Suggest("/give @s casualties_unknown:waterbottle{Li")) {
		if (suggestion.Text == "casualties_unknown:waterbottle{Liquids:") nbt = true;
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, commands = names.Count, lines = console.Lines.Count, names = string.Join(",", names), language = locale.Language,
		speaker = locale.Format("console.chat.public", session.LocalDisplayName, ""), last = last?.Text ?? "", key = last?.Key ?? "",
		lastKind = last == null ? "" : last.Kind.ToString(), heals, healText, healKind, actor = session.LocalDisplayName,
		description, help = locale.T("console.cmd.help.desc"), expectedRefusal = locale.Format("console.command.unknown", "zzz-not-a-command"),
		nbt, canGive = names.Contains("give"), examples });
}))()
