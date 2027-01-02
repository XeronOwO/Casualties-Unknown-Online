// recipe: lab-biopod
// args: mode=s
// returns: ok, localPatient, cutscene, textVisible, resultVisible, body
// Stages a critically ill patient and observes the lab's local Biopod branch.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var lab = EndLabScript.instance;
	var world = WorldGeneration.world;
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (lab == null || world == null || world.biomeDepth != 11 || body == null) {
		return "{\"ok\":false,\"error\":\"no-lab-patient\"}";
	}
	var localPatient = false;
	if (mode == "critical") {
		body.bloodPressure = 0f;
		body.consciousness = 0f;
		localPatient = body.brainDying;
		HarmonyLib.AccessTools.Method(typeof(EndLabScript), "Update").Invoke(lab, null);
	}
	else if (mode == "dismiss") {
		if (world.cutsceneActive && ScrollableText.textExists) {
			var note = HarmonyLib.Traverse.Create(typeof(ScrollableText)).Field("textObj").GetValue<GameObject>();
			note.GetComponent<ScrollableText>().Skip();
		}
	}
	else if (mode != "read") {
		return "{\"ok\":false,\"error\":\"bad-mode\"}";
	}
	return "{\"ok\":true,\"localPatient\":" + (localPatient ? "true" : "false")
		+ ",\"cutscene\":" + (world.cutsceneActive ? "true" : "false")
		+ ",\"textVisible\":" + (ScrollableText.textExists ? "true" : "false")
		+ ",\"resultVisible\":" + (camera.endScreen.gameObject.activeSelf ? "true" : "false")
		+ ",\"body\":" + body.GetInstanceID() + "}";
}))()
