// recipe: arrow-crossing
// args: action=s shaft=s
// serves: casualtiescraft-integration, craft-artwork-scale
// returns: ok, frames, error, watching
// Observe one flight before LateUpdate. In a disposable lane 'before' or 'after' stages a vertical
// displacement on first sight or immediately after the local contact. This substitutes for a dodge.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var shaft = {{s:shaft}};
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.arrow-crossing";
	if (action == "read") {
		var captured = domain.GetData(key) as System.Collections.Generic.List<string>;
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,frames=captured});
	}
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var rows = new System.Collections.Generic.List<string>();
	domain.SetData(key, rows);
	System.Collections.IEnumerator Observe() {
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
		var end = Time.realtimeSinceStartup + 23;
		int first = 0;
		string previous = "";
		Item arrow = null;
		var shifted = false;
		while (Time.realtimeSinceStartup < end && camera && camera.body && rows.Count < 64) {
			yield return null;
			if (!arrow) {
				if (first != 0) { rows.Add("removed"); break; }
				foreach (var item in Item.allItems) {
					if (!item || item.transform.parent || !item.rb || !item.rb.simulated || (item.id != "arrow" && item.id != "plasticarrow")) continue;
					var id = item.GetComponent<CasualtiesUnknownOnline.Abstractions.IModItemIdentity>();
					if (id == null || id.Id.ToString() != shaft) continue;
					arrow = item;
					break;
				}
				if (!arrow) continue;
			}
			if (!arrow || arrow.transform.parent) continue;
			if (first == 0) first = System.Environment.TickCount;
			var flight = arrow.GetComponent("ArrowFlight");
			var type = flight.GetType();
			var path = type.GetField("_path",flags).GetValue(flight);
			var count = path == null ? -1 : ((System.Collections.ICollection)path.GetType().GetField("_pending",flags).GetValue(path)).Count;
			var shot = type.GetField("_shot",flags).GetValue(flight);
			var serial = shot.GetType().GetProperty("Serial",flags).GetValue(shot,null);
			var report = (bool)type.GetField("_reported",flags).GetValue(flight);
			var waiting = type.GetField("_obstacle",flags).GetValue(flight) != null;
			var point = arrow.transform.position;
			if (!shifted && (action == "before" || action == "after" && report)) {
				var body = camera.body;
				var start = body.transform.position;
				body.transform.position = start + UnityEngine.Vector3.up * 4.5f;
				body.rb.position = body.transform.position;
				Physics2D.SyncTransforms();
				rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
					"{0} x{1:F2} y{2:F2} to {3:F2} shaft{4:F2}",action,start.x,start.y,body.transform.position.y,point.x));
				shifted = true;
			}
			var art = arrow.GetComponent<UnityEngine.SpriteRenderer>();
			var length = art && art.enabled && art.sprite
				? art.sprite.bounds.size.y * UnityEngine.Mathf.Abs(art.transform.lossyScale.y) : 0f;
			var mark = string.Format(System.Globalization.CultureInfo.InvariantCulture,
				"{0:F2},{1:F2} v{2:F0} s{3} n{4}{5}{6} length={7:F2}", point.x, point.y,
				arrow.rb.velocity.magnitude, serial, count, waiting ? " wait" : "", report ? " report" : "", length);
			var elapsed = unchecked(System.Environment.TickCount - first);
			if (mark != previous) rows.Add(elapsed.ToString() + " " + mark);
			previous = mark;
			if (elapsed > 1200) break;
		}
	}
	camera.StartCoroutine(Observe());
	return "{\"ok\":true,\"watching\":true}";
}))()
