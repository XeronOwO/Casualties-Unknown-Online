// recipe: body-fluid-forces
// args: none
// serves: direct-body-liquid, host-after-continue
// Exercise native FixedUpdate on the owner's body and each limb at a controlled speed.
// Restore cells and velocities in the same frame, before either participant simulates.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var world = WorldGeneration.world;
	var fluid = FluidManager.main;
	if (!camera || !camera.body || !fluid || !world || world.generatingWorld) return "{\"ok\":false}";
	var body = camera.body;
	var tick = HarmonyLib.AccessTools.Method(typeof(LiquidAffect), "FixedUpdate");
	var field = HarmonyLib.AccessTools.Field(typeof(LiquidAffect), "rb");
	var impulses = new System.Collections.Generic.List<object>();
	void Sample(Rigidbody2D rb, byte liquid, int index) {
		// FixedUpdate samples the transform. An interpolated body can occupy a
		// different cell from the rigidbody between physics steps.
		var cell = world.WorldToBlockPos(rb.transform.position);
		var affect = rb.GetComponent<LiquidAffect>();
		if (affect == null || (Rigidbody2D)field.GetValue(affect) != rb) {
			impulses.Add(new { index, liquid, missing = true });
			return;
		}
		var before = fluid.fluid[cell.x, cell.y];
		var vel = rb.velocity;
		var angular = rb.angularVelocity;
		var wet = affect.wasWater;
		try {
			fluid.fluid[cell.x, cell.y] = liquid;
			affect.wasWater = true;
			rb.velocity = new Vector2(5f, 0f);
			var info = fluid.WaterInfo(cell);
			tick.Invoke(affect, null);
			impulses.Add(new { index, liquid, x = rb.velocity.x, y = rb.velocity.y, enabled = affect.isActiveAndEnabled,
				contact = affect.wasWater, type = info.Item3, drag = info.Item2, buoyancy = info.Item1 });
		} finally {
			fluid.fluid[cell.x, cell.y] = before;
			affect.wasWater = wet;
			rb.velocity = vel;
			rb.angularVelocity = angular;
		}
	}
	var wetness = body.wetness;
	var dirt = body.dirtyness;
	var cleanTime = body.dirtReduceTime;
	try {
		body.dirtyness = 0f;
		// Use only the root for lava. A limb contact would damage flesh and equipment.
		// Zero is the dry control even though empty cells have a drinking fallback.
		for (byte kind = 0; kind <= 7; kind++) Sample(body.rb, kind, -1);
		foreach (var pair in FluidManager.WorldFluidToLiquidID) {
			if (pair.Key >= 8 && pair.Key <= 255) Sample(body.rb, (byte)pair.Key, -1);
		}
		for (var i = 0; i < body.limbs.Length; i++) {
			Sample(body.limbs[i].rb, 1, i);
			Sample(body.limbs[i].rb, 2, i);
		}
	} finally {
		body.wetness = wetness;
		body.dirtyness = dirt;
		body.dirtReduceTime = cleanTime;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, fluid.liquidPushing, body.hasScubaGear, body.standing,
		body.liquidSlipTime, body.liquidRagdollBar, limbCount = body.limbs.Length,
		registry = FluidManager.WorldFluidToLiquidID, impulses });
}))()
