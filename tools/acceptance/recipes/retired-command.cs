// recipe: retired-command
// args: name=s
// serves: retired-command
// Inspect stock console lookups and the typed word while keeping the solo registry intact.
((System.Func<string>)(() => {
	ConsoleScript.CheckForConsole();
	var native = ConsoleScript.instance;
	if (!native) return "{\"ok\":false,\"error\":\"missing-console\"}";
	var name = {{s:name}};
	var prefix = name == "spawncharacter" ? "spawnch" : "dunem";
	var registered = ConsoleScript.SearchExact(name) != null;
	var rows = ConsoleScript.Search(prefix);
	var first = ConsoleScript.SearchFirst(prefix);
	var original = native.descriptionText.text;
	var described = false;
	try
	{
		native.descriptionText.text = "pending";
		native.HandleDescriptionText(new string[] { name, "" });
		described = !string.IsNullOrEmpty(native.descriptionText.text);
	}
	finally
	{
		native.descriptionText.text = original;
	}
	var unaffected = ConsoleScript.SearchFirst("spawncat");
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, name, registered, bodies = UnityEngine.Object.FindObjectsOfType<Body>().Length, rows = rows.Count, completed = first != null, described,
		control = unaffected != null && unaffected.name == "spawncategory",
		visualEffect = DuneMode.dune != null
	});
}))()
