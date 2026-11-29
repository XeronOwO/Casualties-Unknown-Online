// recipe: run-ending-a
// args: mode=s kind=s
// returns: ok, result, error
//
// Legacy unlock check. Invokes the native branch factory and reads the committed kind.
// The full playback case stages the native exit separately.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var kind = {{s:kind}};
	var scene = WorldGeneration.world;
	if (scene == null) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
	if (mode == "call") {
		if (kind == "breach") { scene.SurfaceBreachCutscene(); }
		else { scene.MercEnding(); }
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var authority = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)) as CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl;
	var ending = authority.CurrentRunEnding;
	return "{\"ok\":true,\"result\":\"ending=" + ending + "|mode=" + mode + "\"}";
}))()
