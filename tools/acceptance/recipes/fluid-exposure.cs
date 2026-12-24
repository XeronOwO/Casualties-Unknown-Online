// recipe: fluid-exposure
// args: mode=s
// A local observation window and a host-only liquid source in an isolated test run.
// The source fills open cells only. Simulation, pushes, replication and meters are native/product paths.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	var camera = PlayerCamera.main;
	var fluid = FluidManager.main;
	if (!world || !camera || !camera.body || !fluid || world.generatingWorld) return "{\"ok\":false}";
	var mode = {{s:mode}};
	var body = camera.body;
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.fluid-exposure";
	var frames = domain.GetData(key) as System.Collections.Generic.List<string>;
	if (mode == "stop") {
		domain.SetData(key, null);
	} else if (mode != "read") {
		var start = world.WorldToBlockPos(body.transform.position);
		var kind = mode == "water" ? 1 : mode == "algae" || mode == "algae-current" ? 2 : 0;
		frames = new System.Collections.Generic.List<string>();
		domain.SetData(key, frames);
		System.Collections.IEnumerator Observe() {
			float begin = Time.realtimeSinceStartup;
			float report = 0, fill = 0;
			var layer = world.biomeDepth;
			var original = fluid.liquidPushing;
			try {
				if (mode == "algae-current") {
					fluid.liquidPushing = true;
				}
				while (world && world.biomeDepth == layer && body && fluid && domain.GetData(key) == frames) {
					var dt = Time.realtimeSinceStartup - begin;
					if (dt >= 23f) yield break;
					if (kind != 0 && dt < 12f && dt >= fill) {
						fill = dt + 0.12f;
						for (var x = start.x - 6; x <= start.x + 6; x++) {
							for (var y = start.y + (kind == 2 ? -4 : 4); y <= start.y + 8; y++) {
								if (x > 1 && y > 1 && x < world.width - 1 && y < world.height - 1 &&
									world.GetBlock(new Vector2Int(x,y)) == 0) fluid.fluid[x,y] = (byte)kind;
							}
						}
					}
					if (dt >= report) {
						report = dt + 0.10f;
						var cell = world.WorldToBlockPos(body.transform.position);
						var meter = camera.playerLiquidRagdollBar;
						frames.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
							"{0:F2} {1} {2} {3:F2} {4:F2} {5:F2} {6:F2} {7:F2} {8:F2}",
							dt, fluid.GetLiquid(cell.x,cell.y), body.standing ? 1 : 0, body.transform.position.x, body.transform.position.y,
							body.liquidSlipTime,body.liquidRagdollBar,meter.fillAmount,meter.color.a));
					}
					yield return null;
				}
			} finally {
				if (fluid && mode == "algae-current") {
					fluid.liquidPushing = original;
				}
			}
		}
		camera.StartCoroutine(Observe());
	}
	var here = world.WorldToBlockPos(body.transform.position);
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, fluid.liquidPushing, bind = KeyBinds.GetBind("ragdoll").ToString(),
		liquid = fluid.GetLiquid(here.x, here.y), body.standing, body.alive, frames
	});
}))()
