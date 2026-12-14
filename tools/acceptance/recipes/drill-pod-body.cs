// recipe: drill-pod-body
// args: mode=s x=n y=n bodyInstance=n
// serves: pod-team-wait
// returns: ok, bodyInstance, alive, simulated, x, y, achievementsDisabled, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var at = new UnityEngine.Vector2((float){{n:x}}, (float){{n:y}});
	var expectedBody = {{n:bodyInstance}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (mode == "unpin") {
		var pinned = body;
		if (pinned == null || pinned.GetInstanceID() != expectedBody) {
			pinned = null;
			foreach (var candidate in UnityEngine.Resources.FindObjectsOfTypeAll<Body>()) {
				if (candidate.GetInstanceID() == expectedBody) { pinned = candidate; break; }
			}
		}
		if (pinned != null && pinned.rb != null) pinned.rb.simulated = true;
		return "{\"ok\":true}";
	}
	if (body == null || body.rb == null) return "{\"ok\":false,\"error\":\"no-local-body\"}";
	if (mode == "place") {
		if (body.GetInstanceID() != expectedBody || !body.alive) return "{\"ok\":false,\"error\":\"body-changed\"}";
		body.rb.simulated = false;
		body.rb.position = at;
		body.transform.position = new UnityEngine.Vector3(at.x, at.y, body.transform.position.z);
		body.rb.velocity = UnityEngine.Vector2.zero;
	}
	at = body.transform.position;
	if (mode == "anchor") {
		var ground = UnityEngine.LayerMask.GetMask("Ground");
		var original = at;
		var size = (UnityEngine.Vector2)typeof(Body).GetField("origColSize",
			System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(body);
		if (size.x <= 0f || size.y <= 0f) return "{\"ok\":false,\"error\":\"empty-standing-box\"}";
		// Body.Update forces a crouch when the upper half of the standing collider hits ground.
		var clear = false;
		for (var d = 0; d <= 32 && !clear; d += 2) {
			for (var dx = -12; dx <= 12 && !clear; dx += 2) {
				var test = original + new UnityEngine.Vector2(dx + 1.2f, -d);
				if (UnityEngine.Physics2D.OverlapBox(test + new UnityEngine.Vector2(-0.75f, 0.75f), new UnityEngine.Vector2(5.5f, 1.7f), 0f, ground)) continue;
				clear = true;
				foreach (var offset in new [] { -2.75f, -1.2f, 1.2f }) {
					var head = test + new UnityEngine.Vector2(offset, size.y * 0.25f);
					if (UnityEngine.Physics2D.OverlapBox(head, new UnityEngine.Vector2(size.x, size.y * 0.5f), 0f, ground)) {
						clear = false;
						break;
					}
				}
				if (clear) at = test + new UnityEngine.Vector2(0f, 0.5f);
			}
		}
		if (!clear) return "{\"ok\":false,\"error\":\"no-clear-pod-anchor\"}";
	}
	return Newtonsoft.Json.JsonConvert.SerializeObject(new { ok = true, bodyInstance = body.GetInstanceID(),
		alive = body.alive, simulated = body.rb.simulated, x = at.x, y = at.y, achievementsDisabled = SteamManager.disableAchievements });
}))()
