// recipe: chip-state
// args: none
// serves: chip-command
// Check the switch and the native controls SetUnchippedUI owns on this client.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var view = WoundView.view;
	if (!WorldGeneration.world || !camera || !view || !camera.depthMeter) return "{\"ok\":false,\"error\":\"missing-world-ui\"}";
	var enabled = 0;
	foreach (var control in view.disableWhenUnchipped)
	{
		if (control.activeSelf) enabled++;
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok=true,unchipped=WorldGeneration.unchipped,meter=camera.depthMeter.activeSelf,
		enabled,total=view.disableWhenUnchipped.Count
	});
}))()
