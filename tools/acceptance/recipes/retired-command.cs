// recipe: retired-command
// args: none
// serves: retired-command
// Inspect stock console lookups and the typed word while keeping the solo registry intact.
((System.Func<string>)(() => {
	var native = ConsoleScript.instance;
	if (!native) return "{\"ok\":false,\"error\":\"missing-console\"}";
	var registered = ConsoleScript.SearchExact("dunemode") != null;
	var rows = ConsoleScript.Search("dunem");
	var first = ConsoleScript.SearchFirst("dunem");
	var original = native.descriptionText.text;
	var described = false;
	try
	{
		native.descriptionText.text = "pending";
		native.HandleDescriptionText(new string[] { "DuneMode", "" });
		described = !string.IsNullOrEmpty(native.descriptionText.text);
	}
	finally
	{
		native.descriptionText.text = original;
	}
	var unaffected = ConsoleScript.SearchFirst("spawncat");
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, registered, rows = rows.Count, completed = first != null, described,
		control = unaffected != null && unaffected.name == "spawncategory",
		visualEffect = DuneMode.dune != null
	});
}))()
