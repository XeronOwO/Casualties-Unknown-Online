// recipe: console-game
// args: none
// returns: ok, commands, names, local, spawnAutofill
// Read the fixed table and its live dispatch without executing any delegate or opening the editor.
((System.Func<string>)(() => {
	var bridge = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge", true);
	var input = bridge.GetProperty("ConsoleInput").GetValue(null);
	var dispatch = input.GetType().GetMethod("ShouldRunNativeLocalCommand");
	var names = new System.Collections.Generic.List<string>();
	var local = new System.Collections.Generic.List<string>();
	var spawnAutofill = 0;
	foreach (var command in ConsoleScript.Commands)
	{
		if (command == null || command.custom) continue;
		names.Add(command.name);
		if ((bool)dispatch.Invoke(input, new object[] { command.name, false })) local.Add(command.name);
		if (command.name == "spawn") spawnAutofill = command.argAutofill?.Count ?? 0;
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok=true,commands=names.Count,names=string.Join(";", names),local=string.Join(";", local),spawnAutofill
	});
}))()
