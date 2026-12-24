// recipe: notice-visibility
// args: mode=s
// serves: notice-visibility
// A local help reply remains notifiable throughout the native tasks. Inspect the
// same history and coverage as the UI. The recorded frames verify the actual draw.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	if (!camera || !camera.body) return "{\"ok\":false,\"error\":\"no-local-body\"}";
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var surface = (CasualtiesUnknownOnline.Runtime.GameAdapter.IOnlineUiSurface)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.GameAdapter.IOnlineUiSurface));
	var control = (CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandControl));
	var editor = (CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleInputSession));
	if (mode == "notice") control.TryExecute("/help players");
	if (mode == "craft" && !camera.craftingPanel.activeSelf) camera.OpenCraftScreen();
	if (mode == "injury" && !camera.woundView.activeSelf) camera.ToggleWoundView(false);
	if (mode == "play" || mode == "reset") {
		if (camera.woundView.activeSelf) camera.ToggleWoundView(false);
		if (camera.craftingPanel.activeSelf) camera.OpenCraftScreen();
	}
	if (mode == "reset" && editor.IsOpen) editor.Close();
	var recent = CasualtiesUnknownOnline.Runtime.Session.Commands.ConsoleNotificationPolicy.Recent(control.Lines, System.DateTime.UtcNow, System.TimeSpan.FromSeconds(8), System.TimeSpan.FromSeconds(5), 5);
	var last = control.Lines.LastOrDefault(line => line.Key == "console.help.command");
	var retained = last != null && recent.Contains(last);
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame = Time.frameCount, covered = surface.NativeTaskVisible, chat = editor.IsOpen,
		craft = camera.craftingPanel.activeInHierarchy, wound = camera.woundView.activeInHierarchy,
		scale = camera.craftingPanel.transform.localScale.x, count = control.Lines.Count, retained,
		notice = last == null ? "" : last.CreatedAtUtcTicks.ToString(), recent = recent.Count
	});
}))()
