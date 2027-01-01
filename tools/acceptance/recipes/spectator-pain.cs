// recipe: spectator-pain
// args: none
// returns: ok, pain, error
// Exercise the real limb snapshot and shader without rolling native impact damage.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null || camera.body.limbs.Length <= 5 || camera.body.limbs[5] == null) {
		return "{\"ok\":false,\"error\":\"missing-limb\"}";
	}
	var limb = camera.body.limbs[5];
	limb.pain = 65f;
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true, pain=limb.pain});
}))()
