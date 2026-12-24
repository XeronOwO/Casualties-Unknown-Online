// recipe: marker-gesture
// args: mode=s x=n y=n item=s
// mode: read, observe, single, double, hold. item is a world instance in hex or "-" for screen x,y.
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
	if (target != "-") {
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
	if (mode != "read") {
		if (mode != "single" && mode != "double" && mode != "hold" && mode != "observe")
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
			if (anchor) {
				var center = anchor.bounds.center;
				input.GetMethod("AimAtWorld", flags).Invoke(null, new object[]{center.x, center.y});
			} else {
				input.GetMethod("MoveTo", flags).Invoke(null, new object[]{point.x, point.y});
			}
			yield return null;
			for (int i = 0; i < (mode == "double" ? 2 : 1); i++) {
				if (domain.GetData(key) != events) yield break;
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
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, mode, point.x, point.y, hit=obj ? obj.name : "-",
		ui=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(
			System.Linq.Enumerable.Select(hits, h => h.gameObject.name), 5)), camera.blockItemUsage, camera.radialOpen,
		camera.body.allowUseItem, camera.body.conscious, crafting=camera.craftingPanel.activeInHierarchy,
		paused=PauseHandler.paused, pings=Summary(), shapes, events });
}))()
