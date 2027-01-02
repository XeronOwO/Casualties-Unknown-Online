// recipe: lab-jump
// args: mode=s
// serves: last-layer-gate
// returns: ok, local, id, character, start, peak, speed, frames, ready, jumped, ended
// Observe both rigs before issuing the bind. A round trip can outlast the ascent.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	if (!camera || !camera.body || !EndLabScript.instance) return "{\"ok\":false,\"error\":\"no-lab\"}";
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.lab.jump";
	if (mode == "owner" || mode == "peer") {
		var local = mode == "owner";
		var actor = camera.body;
		if (!local) {
			var remote = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
				.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
			var peers = UnityEngine.Object.FindObjectsOfType<Body>().Where(b => b != camera.body && b.GetComponent(remote)).ToArray();
			if (peers.Length != 1) return "{\"ok\":false,\"error\":\"expected-one-peer\"}";
			actor = peers[0];
		}
		var ready = !local || (actor.grounded && actor.standing && !actor.forceWalk
			&& HarmonyLib.Traverse.Create(actor).Field("movingAllowed").GetValue<bool>()
			&& HarmonyLib.Traverse.Create(actor).Field("jumpCooldown").GetValue<float>() <= 0f);
		var start = actor.transform.position.y;
		var state = new int[] { actor.GetInstanceID(), actor.charType, local ? 1 : 0, ready ? 1 : 0, 0, 0, 0 };
		var motion = new float[] { start, start, 0f };
		domain.SetData(key, state);
		domain.SetData(key + ".motion", motion);
		System.Collections.IEnumerator WatchJump() {
			var end = new WaitForEndOfFrame();
			var until = Time.realtimeSinceStartup + 8f;
			while (actor && Time.realtimeSinceStartup < until && state[5] == 0) {
				yield return end;
				if (!actor) break;
				state[4]++;
				var y = actor.transform.position.y;
				motion[1] = Mathf.Max(motion[1], y);
				if (local) {
					if (!actor.grounded && y > start + 0.35f && actor.rb.velocity.y > 0.4f) {
						motion[2] = actor.rb.velocity.y;
						state[5] = 1;
					}
				} else if (y > start + 0.25f) {
					state[5] = 1;
				}
			}
			state[6] = 1;
		}
		if (ready) camera.StartCoroutine(WatchJump());
	}
	var current = domain.GetData(key) as int[];
	var values = domain.GetData(key + ".motion") as float[];
	if (current == null || values == null) return "{\"ok\":false,\"error\":\"not-armed\"}";
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, id = current[0], character = current[1], local = current[2] != 0, ready = current[3] != 0,
		frames = current[4], jumped = current[5] != 0, ended = current[6] != 0, start = values[0], peak = values[1], speed = values[2]
	});
}))()
