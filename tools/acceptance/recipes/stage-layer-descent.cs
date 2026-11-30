// recipe: stage-layer-descent
// args: depth=n
// returns: ok, old, depth, error
//
// Stages the preceding layer and starts the native one-layer descent on the
// same game-thread dispatch. WorldGeneration.Update can otherwise see depth 10
// under a body still above the surface threshold and start a surface ending.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
	if (EndLabScript.instance != null) { return "{\"ok\":false,\"error\":\"ending-lab-still-loaded\"}"; }
	var depth = (int)({{n:depth}});
	var old = world.biomeDepth;
	world.biomeDepth = depth;
	world.StartCoroutine(world.RegenerateWorld(false));
	return "{\"ok\":true,\"old\":" + old
		+ ",\"depth\":" + world.biomeDepth + "}";
}))()
