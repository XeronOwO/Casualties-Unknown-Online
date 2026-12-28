// recipe: teammate-menu
// args: mode=s peer=s
// returns: ok, mode, edge, targetMatched, open, error
//
// Send a Unity mouse event through the normal menu handler at an actual displayed name or arrow.
// No operating system cursor or window focus changes. An item at the same point still takes precedence.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	if (!ulong.TryParse({{s:peer}}, out var peer) || peer == 0) { return "{\"ok\":false,\"error\":\"bad-peer\"}"; }
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	if (mode == "pan" || mode == "restore")
	{
		var camera = PlayerCamera.main;
		if (!camera || !camera.body || !UnityEngine.Camera.main) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
		camera.isFreecam = mode == "pan";
		if (camera.isFreecam)
		{
			ConsoleScript.instance.freecamPos = (UnityEngine.Vector2)camera.body.transform.position
				- UnityEngine.Vector2.up * (UnityEngine.Camera.main.orthographicSize * 3f);
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode });
	}
	var plugin = System.Linq.Enumerable.SingleOrDefault(UnityEngine.Resources.FindObjectsOfTypeAll(System.Type.GetType("CasualtiesUnknownOnline.PluginHost, CasualtiesUnknownOnline", true)));
	if (!plugin) { return "{\"ok\":false,\"error\":\"no-plugin\"}"; }
	System.Func<object,string,object> field = (value, name) => value.GetType().GetField(name, flags).GetValue(value);
	var host = field(plugin, "_onlineUi");
	var ctx = field(host, "_context");
	var overlay = field(host, "_onlineUi");
	var menu = field(overlay, "_contextMenu");
	var surface = (CasualtiesUnknownOnline.Runtime.GameAdapter.IOnlineUiSurface)field(host, "_surface");
	var point = new UnityEngine.Vector2(0f, 0f);
	var edge = false;
	var found = false;
	if (mode == "open" || mode == "arrow")
	{
		foreach (var graphic in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Graphic>())
		{
			if (!graphic.isActiveAndEnabled || graphic.name != (mode == "arrow" ? "Marker Shape" : "Marker Label")) { continue; }
			var canvas = graphic.canvas.rootCanvas;
			var camera = canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
			point = UnityEngine.RectTransformUtility.WorldToScreenPoint(camera, graphic.rectTransform.position);
			if (surface.MemberAtScreenPoint(point.x, point.y) != peer) { continue; }
			edge = mode == "arrow";
			found = true;
			break;
		}
		if (!found) { return "{\"ok\":false,\"error\":\"missing-visible-member-marker\"}"; }
	}
	if (mode != "read")
	{
		var evt = new UnityEngine.Event { type = UnityEngine.EventType.MouseDown, button = mode == "dismiss" ? 0 : 1,
			mousePosition = new UnityEngine.Vector2(point.x, UnityEngine.Screen.height - point.y) };
		var blocked = (System.Func<bool>)System.Delegate.CreateDelegate(typeof(System.Func<bool>), overlay, overlay.GetType().GetMethod("BlocksWorldMenu", flags));
		menu.GetType().GetMethod("HandlePointer", flags).Invoke(menu, new object[] { ctx, false, blocked, evt });
	}
	var selected = field(menu, "_targetSteamId");
	var open = selected != null;
	var targetMatched = open && (ulong)selected == peer;
	var ok = mode == "read" || (mode == "dismiss" ? !open : targetMatched);
	return System.Text.Json.JsonSerializer.Serialize(new { ok, mode, edge, targetMatched, open, error = ok ? "" : "gesture-did-not-reach-target" });
}))()
