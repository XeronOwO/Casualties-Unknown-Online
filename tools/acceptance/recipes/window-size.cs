// recipe: window-size
// args: width=n height=n
// serves: scaled chat and pointer checks on isolated acceptance clients
// returns: ok, width, height, error
// Returns the previous dimensions. Wait for screen-size before observing or interacting with the new layout.
((System.Func<string>)(() => {
	var width = (int){{n:width}};
	var height = (int){{n:height}};
	if (UnityEngine.Screen.fullScreen || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0)
		return "{\"ok\":false,\"error\":\"requires-windowed-acceptance\"}";
	if (width < 640 || height < 360 || width > 7680 || height > 4320)
		return "{\"ok\":false,\"error\":\"invalid-size\"}";
	var previous = new { ok = true, width = UnityEngine.Screen.width, height = UnityEngine.Screen.height };
	UnityEngine.Screen.SetResolution(width, height, false);
	return System.Text.Json.JsonSerializer.Serialize(previous);
}))()
