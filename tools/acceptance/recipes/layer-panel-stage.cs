// recipe: layer-panel-stage
// args: action=s
// Stages the movement setting and floor position for the native-input check.
((System.Func<string>)(() => {
	var action = {{s:action}};
	var world = WorldGeneration.world;
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (world == null || !world.worldExists || world.generatingWorld || world.biomeDepth >= 8 || body == null) {
		return "{\"ok\":false,\"error\":\"requires-a-settled-ordinary-layer\"}";
	}
	switch (action) {
		case "movement-on":
		case "movement-off":
			WorldGeneration.runSettings["allowlayerendmovement"] = action == "movement-on";
			break;
		case "floor":
			body.transform.position = new Vector3(0, -(float)world.halfHeight + 2.6f, body.transform.position.z);
			body.rb.velocity = Vector2.zero;
			Physics2D.SyncTransforms();
			break;
		default:
			return "{\"ok\":false,\"error\":\"unknown-layer-setup\"}";
	}
	return "{\"ok\":true}";
}))()
