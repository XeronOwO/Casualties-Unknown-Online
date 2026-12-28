// recipe: marker-gesture
// args: mode=s x=n y=n item=s
// mode: read, observe, single, double, hold. item is a world instance in hex or "-" for screen x,y.
// "world" holds the pointer on world coordinates during camera travel. A repeat first
// marks a different point, then moves to the requested spot inside the upgrade window.
// Use game frames for the down/up edges: two separate driver calls may exceed the double-click window.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var service = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(
		typeof(CasualtiesUnknownOnline.Runtime.Session.World.ILocationPingControl))
		as CasualtiesUnknownOnline.Runtime.Session.World.ILocationPingControl;
	if (!camera || !camera.body || !Camera.main || service == null) return "{\"ok\":false,\"error\":\"no-world\"}";
	var mode = {{s:mode}};
	var point = new Vector2((float){{n:x}}, (float){{n:y}});
	var target = {{s:item}};
	Collider2D anchor = null;
	var worldPoint = target == "world";
	var goal = point;
	if (worldPoint) point = Camera.main.WorldToScreenPoint(goal);
	if (!worldPoint && target != "-") {
		var id = System.Convert.ToUInt64(target, 16);
		var tag = System.Linq.Enumerable.FirstOrDefault(
			UnityEngine.Object.FindObjectsOfType<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>(), t => t.Id == id);
		if (!tag || !tag.TryGetComponent<Collider2D>(out var collider) || !collider.enabled)
			return "{\"ok\":false,\"error\":\"no-item-collider\"}";
		anchor = collider;
		point = Camera.main.WorldToScreenPoint(collider.bounds.center);
	}
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.marker";
	var events = domain.GetData(key) as System.Collections.Generic.List<string>;
	string Summary() => string.Join(",", System.Linq.Enumerable.Select(service.ActivePings, p =>
		p.SenderSteamId.ToString("X") + ":" + p.Kind + ":" + p.PlacedAtMs));
	if (mode != "read" && mode != "capture") {
		if (mode != "single" && mode != "double" && mode != "hold" && mode != "observe" && mode != "retarget")
			return "{\"ok\":false,\"error\":\"bad-mode\"}";
		var input = System.Linq.Enumerable.First(System.Linq.Enumerable.Select(domain.GetAssemblies(),
		a => a.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput")), t => t != null);
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
		events = new System.Collections.Generic.List<string>();
		domain.SetData(key, events);
		var start = Time.realtimeSinceStartup;
		void Note(string text) => events.Add((int)((Time.realtimeSinceStartup - start) * 1000) + " " + text);
		System.Collections.IEnumerator Watch() {
			string last = null;
			while (camera && domain.GetData(key) == events && Time.realtimeSinceStartup - start < 16) {
				var state = Summary();
				if (last != state) Note("markers=" + state);
				last = state;
				yield return null;
			}
		}
		System.Collections.IEnumerator Click() {
			if (worldPoint) {
				input.GetMethod("AimAtWorld", flags).Invoke(null, new object[]{goal.x, goal.y + (mode == "retarget" ? 3f : 0f)});
			} else if (anchor) {
				var center = anchor.bounds.center;
				input.GetMethod("AimAtWorld", flags).Invoke(null, new object[]{center.x, center.y});
			} else {
				input.GetMethod("MoveTo", flags).Invoke(null, new object[]{point.x, point.y});
			}
			yield return null;
			for (int i = 0; i < (mode == "double" || mode == "retarget" ? 2 : 1); i++) {
				if (domain.GetData(key) != events) yield break;
				if (i == 1 && mode == "retarget") {
					input.GetMethod("AimAtWorld", flags).Invoke(null, new object[]{goal.x, goal.y});
					yield return null;
				}
				try {
					input.GetMethod("Press", flags).Invoke(null, new object[]{2});
					Note("down");
					yield return null;
					if (mode == "hold") {
						var until = Time.realtimeSinceStartup + 0.8f;
						while (Time.realtimeSinceStartup < until) yield return null;
					}
				} finally {
					input.GetMethod("Release", flags).Invoke(null, new object[]{2});
					Note("up");
				}
				yield return null;
				yield return null;
			}
		}
		camera.StartCoroutine(Watch());
		if (mode != "observe") camera.StartCoroutine(Click());
	}
	var hits = UIUtil.GetEventSystemRaycastResults(point);
	var obj = Physics2D.OverlapPoint(Camera.main.ScreenToWorldPoint(point), LayerMask.GetMask("Item"));
	var shapes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(
		System.Linq.Enumerable.Where(UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Graphic>(), g => g.name == "Marker Shape"),
		g => new { x=g.transform.position.x, y=g.transform.position.y, g.raycastTarget, g.enabled }));
	var kind = "";
	var distance = -1f;
	var tint = -1f;
	var visible = false;
	var imageX = 0f;
	var imageY = 0f;
	var viewerDistance = Vector2.Distance(goal, camera.body.transform.position);
	var coveringNames = 0;
	var count = 0;
	foreach (var ping in service.ActivePings) {
		count++;
		kind = ping.Kind.ToString();
		distance = Vector2.Distance(new Vector2(ping.X, ping.Y), goal);
		var screen = Camera.main.WorldToScreenPoint(new Vector3(ping.X, ping.Y, 0));
		imageX = screen.x;
		imageY = Screen.height - screen.y;
		foreach (var graphic in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Graphic>()) {
			if (graphic.name != "Marker Shape" || !graphic.isActiveAndEnabled || graphic.raycastTarget) continue;
			var canvas = graphic.canvas;
			var at = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, graphic.transform.position);
			if (Vector2.Distance(at, screen) > 5f) continue;
			visible = true;
			tint = graphic.color.a;
			if (mode == "capture") {
				var center = graphic.rectTransform.localPosition;
				var frame = new Rect(center.x - 36f, center.y - 30f, 72f, 78f);
				foreach (var label in UnityEngine.Object.FindObjectsOfType<TMPro.TextMeshProUGUI>()) {
					if (label.name != "Marker Label" || !label.isActiveAndEnabled || label.rectTransform.parent != graphic.rectTransform.parent) continue;
					var pos = label.rectTransform.localPosition;
					var height = label.rectTransform.rect.height;
					var width = label.preferredWidth;
					if (frame.Overlaps(new Rect(pos.x - width / 2, pos.y - height / 2, width, height))) coveringNames++;
				}
			}
		}
	}
	if (mode == "capture") {
		var root = System.Environment.GetEnvironmentVariable("CUO_SAVE_ROOT");
		if (string.IsNullOrEmpty(root) || !System.IO.Path.IsPathRooted(root)) return "{\"ok\":false,\"error\":\"no-isolation\"}";
		var file = "ping-" + kind + "-" + System.Diagnostics.Process.GetCurrentProcess().Id + "-" + Time.frameCount + ".png";
		ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(root)), file));
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, mode, point.x, point.y, visible, tint, kind, count, distance, imageX, imageY, viewerDistance, coveringNames, hit=obj ? obj.name : "-",
		ui=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(
			System.Linq.Enumerable.Select(hits, h => h.gameObject.name), 5)), camera.blockItemUsage, camera.radialOpen,
		camera.body.allowUseItem, camera.body.conscious, crafting=camera.craftingPanel.activeInHierarchy,
		paused=PauseHandler.paused, pings=Summary(), shapes, events });
}))()
