// recipe: cargo-pod
// args: mode=s
// serves: cargo-pod, medical-chart
// returns: ok, depth, bodyInstance, alive, standing, cargo, cargoVisible, remoteBody, remoteCargo, remoteCargoVisible, podInstance, ready, started, inRange, podX, podY, radius, regenerating, error
// Use the generated pod and its real OnUse entry. Medical-chart alone uses the direct implant/remove fixture.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var world = WorldGeneration.world;
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (world == null || body == null) { return "{\"ok\":false,\"error\":\"no-world-body\"}"; }
	if (mode == "stand" && body.hasCargo && !body.standing) { body.Stand(false); }
	var peer = (Body)null;
	foreach (var other in UnityEngine.Object.FindObjectsOfType<Body>()) {
		if (other != body && other.transform.root.name.StartsWith("Character_", System.StringComparison.Ordinal)) {
			peer = other;
			break;
		}
	}
	var visible = false;
	if (peer != null && peer.cargo != null && peer.cargo.activeInHierarchy) {
		foreach (var part in peer.cargo.GetComponentsInChildren<UnityEngine.SpriteRenderer>()) {
			if (part.enabled && part.sprite != null && part.color.a > 0f) { visible = true; }
		}
	}
	var pods = UnityEngine.Object.FindObjectsOfType<CargoDrillPod>(true);
	var pod = pods.Length == 1 ? pods[0] : null;
	if (mode == "arrive" || mode == "away") {
		if (pod == null) { return "{\"ok\":false,\"error\":\"no-unique-generated-pod\"}"; }
		var target = pod.transform.position + (mode == "arrive" ? UnityEngine.Vector3.up : new UnityEngine.Vector3(36f, 1f, 0f));
		body.transform.position = target;
		body.rb.position = target;
		body.rb.velocity = UnityEngine.Vector2.zero;
	}
	if (mode == "implant") {
		body.EmbedCargo();
		body.Heal(false);
	}
	if (mode == "remove") {
		body.RemoveCargo();
	}
	var radius = pod == null ? 0f : 10f * pod.GetComponent<UsableObject>().rangeMultiplier;
	var inRange = pod != null && UnityEngine.Vector2.Distance(body.transform.position, pod.transform.position) < radius;
	if (mode == "use" || mode == "use-twice") {
		if (!inRange) { return "{\"ok\":false,\"error\":\"outside-native-use-range\"}"; }
		pod.OnUse();
		if (mode == "use-twice") { pod.OnUse(); }
	}
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var ready = pod != null && (bool)typeof(CargoDrillPod).GetField("didReady", flags).GetValue(pod);
	var started = pod != null && (bool)typeof(CargoDrillPod).GetField("started", flags).GetValue(pod);
	var regenerating = (bool)typeof(WorldGeneration).GetField("doingRegen", flags | System.Reflection.BindingFlags.Public).GetValue(world);
	var position = pod == null ? UnityEngine.Vector3.zero : pod.transform.position;
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	return "{\"ok\":true,\"depth\":" + world.biomeDepth + ",\"bodyInstance\":" + body.GetInstanceID()
		+ ",\"standing\":" + (body.standing ? "true" : "false")
		+ ",\"alive\":" + (body.alive ? "true" : "false") + ",\"podInstance\":" + (pod == null ? 0 : pod.GetInstanceID())
		+ ",\"cargo\":" + (body.hasCargo ? "true" : "false")
		+ ",\"cargoVisible\":" + (body.cargo != null && body.cargo.activeSelf ? "true" : "false")
		+ ",\"remoteBody\":" + (peer != null ? "true" : "false")
		+ ",\"remoteCargo\":" + (peer != null && peer.hasCargo ? "true" : "false")
		+ ",\"remoteCargoVisible\":" + (visible ? "true" : "false")
		+ ",\"ready\":" + (ready ? "true" : "false") + ",\"started\":" + (started ? "true" : "false")
		+ ",\"inRange\":" + (inRange ? "true" : "false") + ",\"regenerating\":" + (regenerating ? "true" : "false")
		+ ",\"podX\":" + position.x.ToString("R", inv) + ",\"podY\":" + position.y.ToString("R", inv)
		+ ",\"radius\":" + radius.ToString("R", inv) + "}";
}))()
