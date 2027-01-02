// recipe: fluid-lane
// args: mode=s left=n floor=n depth=n liquid=n
// serves: liquid-movement
// The host sets the contents of a walled, 32-cell-wide test pool. Use stage-bind
// for movement. Track both bodies through entry, travel, exit and replication.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var world = WorldGeneration.world;
	var fluid = FluidManager.main;
	if (!camera || !camera.body || !world || !fluid || world.generatingWorld) return "{\"ok\":false,\"error\":\"no-world\"}";
	var mode = {{s:mode}};
	var depth = (int){{n:depth}};
	var liquid = (int){{n:liquid}};
	var body = camera.body;
	if (mode == "fill") {
		var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
		if (session.Role != CasualtiesUnknownOnline.Runtime.Session.SessionRole.Host || depth < 0 || depth > 8 || liquid < 0 || liquid > 2)
			return "{\"ok\":false,\"error\":\"invalid-pool\"}";
		var origin = world.WorldToBlockPos(new Vector2((float){{n:left}}, (float){{n:floor}}));
		if (origin.x < 1 || origin.x + 32 >= world.width || origin.y < 1 || origin.y + 8 >= world.height)
			return "{\"ok\":false,\"error\":\"outside-world\"}";
		for (int x = origin.x; x < origin.x + 32; x++) {
			for (int y = 1; y <= 8; y++) {
				if (world.GetBlock(new Vector2Int(x, origin.y + y)) == 0)
					fluid.SetLiquid(x, origin.y + y, (byte)(y <= depth ? liquid : 0));
			}
		}
	}
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.fluid-lane";
	var samples = domain.GetData(key) as System.Collections.Generic.List<object>;
	var driver = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
	Body peer = null;
	foreach (var other in UnityEngine.Object.FindObjectsOfType<Body>()) {
		if (other != body && other.GetComponent(driver)) { peer = other; break; }
	}
	object Read() {
		var p = (Vector2)body.transform.position;
		var foot = p - Vector2.up * (body.col.size.y * 0.5f - 0.5f);
		return new { p.x, p.y, vx=body.rb.velocity.x, vy=body.rb.velocity.y, input=body.moveDir.x,
			feet=fluid.GetLiquid(foot), center=fluid.GetLiquid(p), head=fluid.GetLiquid((Vector2)body.limbs[0].transform.position),
			body.standing, body.conscious, body.hasScubaGear, body.grounded, body.liquidSlipTime,
			otherX=peer ? peer.transform.position.x : float.MinValue, time=Time.fixedTime };
	}
	if (mode == "track") {
		samples = new System.Collections.Generic.List<object>();
		domain.SetData(key, samples);
		System.Collections.IEnumerator Observe() {
			var step = new WaitForFixedUpdate();
			var start = Time.realtimeSinceStartup;
			while (body && fluid && domain.GetData(key) == samples && samples.Count < 500 && Time.realtimeSinceStartup - start < 10f) {
				samples.Add(Read());
				yield return step;
			}
		}
		camera.StartCoroutine(Observe());
	}
	if (mode == "stop") domain.SetData(key, null);
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true, fluid.liquidPushing, state=Read(), frames=mode == "stop" ? samples : null});
}))()
