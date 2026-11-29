// recipe: endless-heart
// args: mode=s
// returns: ok, depth, loops, endless, heart, started, movementLocked, cargo, body, settled
//
// Enters the generated Heart layer or invokes the native proximity update with a standing body in range.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	if (mode == "stop-trace") {
		System.AppContext.SetSwitch("CUO.TraceWorldPlacement", false);
		return "{\"ok\":true}";
	}
	var world = WorldGeneration.world;
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (world == null || body == null) { return "{\"ok\":false,\"error\":\"no-world-body\"}"; }
	var regen = HarmonyLib.AccessTools.Field(typeof(WorldGeneration), "doingRegen");
	var started = HarmonyLib.AccessTools.Field(typeof(BlueHeart), "cutsceneStarted");
	var heart = BlueHeart.main;

	if (mode == "enter") {
		System.AppContext.SetSwitch("CUO.TraceWorldPlacement", true);
		WorldGeneration.runSettings["endless"] = true;
		world.biomeDepth = 8;
		world.StartCoroutine(world.RegenerateWorld(false));
	}
	else if (mode == "arrive") {
		if (heart == null || world.biomeDepth != 9 || !WorldGeneration.GetRunSettingBool("endless")) {
			return "{\"ok\":false,\"error\":\"no-endless-heart\"}";
		}
		body.transform.position = heart.transform.position + UnityEngine.Vector3.right * 2f;
		body.standing = true;
		HarmonyLib.AccessTools.Method(typeof(BlueHeart), "Update").Invoke(heart, null);
	}
	else if (mode != "read") {
		return "{\"ok\":false,\"error\":\"bad-mode\"}";
	}

	return "{\"ok\":true,\"depth\":" + world.biomeDepth
		+ ",\"loops\":" + world.endlessLoops
		+ ",\"endless\":" + (WorldGeneration.GetRunSettingBool("endless") ? "true" : "false")
		+ ",\"heart\":" + (heart != null ? "true" : "false")
		+ ",\"started\":" + (heart != null && (bool)started.GetValue(heart) ? "true" : "false")
		+ ",\"movementLocked\":" + (body.forceNoMovement ? "true" : "false")
		+ ",\"cargo\":" + (body.hasCargo ? "true" : "false")
		+ ",\"body\":" + body.GetInstanceID()
		+ ",\"settled\":" + (!world.generatingWorld && world.worldExists && !(bool)regen.GetValue(world) ? "true" : "false") + "}";
}))()
