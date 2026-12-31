// recipe: teammate-menu
// args: mode=s peer=s
// returns: ok, mode, edge, onScreen, x, y, targetMatched, open, buttons, lightRows, outlinedRows, error
//
// Send a Unity mouse event through the normal menu handler at the rendered head. Check passive labels and arrows separately.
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
	var anchors = (CasualtiesUnknownOnline.Runtime.GameAdapter.IPlayerAnchorQuery)field(ctx, "AnchorQuery");
	var point = new UnityEngine.Vector2(0f, 0f);
	var edge = mode == "arrow";
	var item = (CasualtiesUnknownOnline.Runtime.GameAdapter.IWorldItemPointer)field(ctx, "WorldItemPointer");
	var blocked = (System.Func<bool>)System.Delegate.CreateDelegate(typeof(System.Func<bool>), overlay, overlay.GetType().GetMethod("BlocksWorldMenu", flags));
	System.Func<UnityEngine.Vector2,bool> pickup = pos => item.IsWorldItemUnderPointer(pos.x, UnityEngine.Screen.height - pos.y);
	System.Action<UnityEngine.Vector2> press = pos =>
	{
		var evt = new UnityEngine.Event { type = UnityEngine.EventType.MouseDown, button = mode == "dismiss" ? 0 : 1,
			mousePosition = new UnityEngine.Vector2(pos.x, UnityEngine.Screen.height - pos.y) };
		menu.GetType().GetMethod("HandlePointer", flags).Invoke(menu, new object[] { ctx, false, blocked, evt });
	};
	var pickupWon = false;
	var onScreen = anchors.TryGetRemoteBodyBounds(peer, out var primary);
	if (mode == "overlap" || mode == "shared-point")
	{
		var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)field(ctx, "Session");
		var found = false;
		foreach (var other in session.InWorldRemoteSteamIds())
		{
			if (!onScreen || other == peer || !anchors.TryGetRemoteBodyBounds(other, out var secondary)) { continue; }
			var left = UnityEngine.Mathf.Max(primary.Left, secondary.Left);
			var right = UnityEngine.Mathf.Min(primary.Right, secondary.Right);
			var top = UnityEngine.Mathf.Max(primary.Top, secondary.Top);
			var bottom = UnityEngine.Mathf.Min(primary.Bottom, secondary.Bottom);
			if (left >= right || top >= bottom) { continue; }
			point = new UnityEngine.Vector2((left + right) / 2f, UnityEngine.Screen.height - (top + bottom) / 2f);
			if (mode == "shared-point")
			{
				// Wait for the rendered bodies to reach the host. The centre of one
				// teammate must also lie inside the other and hit a native body.
				var mask = UnityEngine.LayerMask.GetMask("Body", "Limb");
				foreach (var area in new[] { primary, secondary })
				{
					if (area.X < left || area.X > right || area.Y < top || area.Y > bottom) { continue; }
					point = new UnityEngine.Vector2(area.X, UnityEngine.Screen.height - area.Y);
					if (!UnityEngine.Physics2D.OverlapPoint(UnityEngine.Camera.main.ScreenToWorldPoint(point), mask)) { continue; }
					return System.Text.Json.JsonSerializer.Serialize(new { ok=true, point.x, point.y });
				}
				continue;
			}
			if (pickup(point))
			{
				press(point);
				if (field(menu, "_targetSteamId") != null) return "{\"ok\":false,\"error\":\"item-lost-priority\"}";
				pickupWon = true;
			}
			foreach (var fy in new [] { 0.5f, 0.25f, 0.75f, 0.1f, 0.9f })
			{
				foreach (var fx in new [] { 0.5f, 0.3f, 0.7f })
				{
					point = new UnityEngine.Vector2(UnityEngine.Mathf.Lerp(left, right, fx), UnityEngine.Screen.height - UnityEngine.Mathf.Lerp(top, bottom, fy));
					if (pickup(point)) { continue; }
					found = true;
					break;
				}
				if (found) { break; }
			}
			if (found) { break; }
		}
		if (!found) return "{\"ok\":true,\"open\":false,\"ready\":false}";
	}
	else if (mode == "open" || mode == "blocked")
	{
		float x = 0f, y = 0f;
		if (!onScreen || !anchors.TryGetRemoteHeadPosition(peer, out x, out y))
			return "{\"ok\":false,\"error\":\"no-visible-body\"}";
		point = UnityEngine.Camera.main.WorldToScreenPoint(new UnityEngine.Vector3(x, y, 0f));
		if (mode == "open" && pickup(point))
		{
			// Leave the item alone. Choose a clear point on the same player's torso.
			foreach (var fx in new [] { 0.5f, 0.25f, 0.75f, 0.1f, 0.9f })
			{
				foreach (var ratio in new [] { 0.45f, 0.6f, 0.3f, 0.75f, 0.15f, 0.9f })
				{
					var torso = new UnityEngine.Vector2(UnityEngine.Mathf.Lerp(primary.Left, primary.Right, fx),
						UnityEngine.Screen.height - UnityEngine.Mathf.Lerp(primary.Top, primary.Bottom, ratio));
					if (!pickup(torso)) { point = torso; break; }
				}
				if (!pickup(point)) { break; }
			}
		}
	}
	else if (mode == "label" || edge)
	{
		var found = false;
		foreach (var graphic in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Graphic>())
		{
			if (!graphic.isActiveAndEnabled || graphic.name != (edge ? "Marker Shape" : "Marker Label")) { continue; }
			var canvas = graphic.canvas.rootCanvas;
			var camera = canvas.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
			point = UnityEngine.RectTransformUtility.WorldToScreenPoint(camera, graphic.rectTransform.position);
			if (edge && onScreen) continue;
			found = true;
			break;
		}
		if (!found) { return "{\"ok\":false,\"error\":\"missing-marker\"}"; }
	}
	if (mode != "read") { press(point); }
	var insideMenu = true;
	var buttons = 0;
	var panelAlpha = 0f;
	var width = 0f;
	var height = 0f;
	var lightRows = true;
	var outlinedRows = 0;
	var marks = 0;
	var prefixes = 0;
	if (mode == "read")
	{
		var panel = UnityEngine.GameObject.Find("CUO Online UI Player Menu");
		if (panel != null)
		{
			var rect = (UnityEngine.RectTransform)panel.transform;
			panelAlpha = panel.GetComponent<UnityEngine.UI.Image>().color.a;
			width = rect.rect.width;
			height = rect.rect.height;
			foreach (var button in panel.GetComponentsInChildren<UnityEngine.UI.Button>(false))
			{
				var text = button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
				if (text && text.text.StartsWith("#", System.StringComparison.Ordinal)) { prefixes++; }
				var marker = button.transform.Find("Target");
				if (marker && marker.GetComponent<UnityEngine.UI.Image>().enabled) { marks++; }
				var normal = button.colors.normalColor.a;
				var hover = button.colors.highlightedColor.a;
				var pressed = button.colors.pressedColor.a;
				if (button.image == null || !button.image.isActiveAndEnabled || button.image.sprite != null || !button.image.raycastTarget
					|| button.image.color.a <= 0f || button.image.color.a > 0.31f || normal <= 0f || normal > 0.1f
					|| hover <= normal || pressed <= hover || pressed > 0.31f) { lightRows = false; }

				// Measure the edges on the actual button. Four objects stacked on one edge do not make a usable outline.
				var row = (UnityEngine.RectTransform)button.transform;
				var sides = 0;
				var lines = 0;
				foreach (UnityEngine.Transform child in row)
				{
					if (!child.name.StartsWith("CUO Menu Row Edge ", System.StringComparison.Ordinal)) { continue; }
					lines++;
					var line = child as UnityEngine.RectTransform;
					var image = child.GetComponent<UnityEngine.UI.Image>();
					if (line == null || image == null || !image.isActiveAndEnabled || image.raycastTarget
						|| image.color.a < 0.4f || image.color.a > 0.65f || image.color.r < 0.9f || image.color.g < 0.9f || image.color.b < 0.9f) { continue; }
					var center = row.InverseTransformPoint(line.TransformPoint(line.rect.center));
					if (line.rect.height >= 1f && line.rect.height <= 2f && UnityEngine.Mathf.Abs(line.rect.width - row.rect.width) <= 1f
						&& UnityEngine.Mathf.Abs(center.x - row.rect.center.x) <= 1f)
					{
						if (UnityEngine.Mathf.Abs(center.y - row.rect.yMin) <= 1f) { sides |= 1; }
						if (UnityEngine.Mathf.Abs(center.y - row.rect.yMax) <= 1f) { sides |= 2; }
					}
					if (line.rect.width >= 1f && line.rect.width <= 2f && UnityEngine.Mathf.Abs(line.rect.height - row.rect.height) <= 1f
						&& UnityEngine.Mathf.Abs(center.y - row.rect.center.y) <= 1f)
					{
						if (UnityEngine.Mathf.Abs(center.x - row.rect.xMin) <= 1f) { sides |= 4; }
						if (UnityEngine.Mathf.Abs(center.x - row.rect.xMax) <= 1f) { sides |= 8; }
					}
				}
				if (lines == 4 && sides == 15) { outlinedRows++; }
				var corners = new UnityEngine.Vector3[4];
				((UnityEngine.RectTransform)button.transform).GetWorldCorners(corners);
				foreach (var corner in corners)
				{
					var x = rect.InverseTransformPoint(corner).x;
					if (x < rect.rect.xMin - 1f || x > rect.rect.xMax + 1f) { insideMenu = false; }
				}
				buttons++;
			}
		}
	}
	var selected = field(menu, "_targetSteamId");
	var open = selected != null;
	var targetMatched = open && (ulong)selected == peer;
	var sessionView = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)field(ctx, "Session");
	var visibility = (CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.IPlayerInteractionVisibility)field(ctx, "Visibility");
	var ok = mode == "read" || mode == "overlap" && open || (mode == "dismiss" || mode == "label" || mode == "blocked" || edge ? !open : targetMatched);
	return System.Text.Json.JsonSerializer.Serialize(new { ok, mode, edge, onScreen, pickupWon, insideMenu, buttons, panelAlpha, lightRows, outlinedRows, width, height, marks, prefixes, x = point.x, y = point.y, targetMatched, open, overItem = pickup(point), overUi = blocked(), nativeTask = field(ctx, "NativeTaskVisible"),
		watching = field(ctx, "IsSpectator"), sight = visibility.HasLineOfSight(sessionView.LocalSteamId, peer), left = primary.Left, top = primary.Top, right = primary.Right, bottom = primary.Bottom, error = ok ? "" : "gesture-did-not-reach-target" });
}))()
