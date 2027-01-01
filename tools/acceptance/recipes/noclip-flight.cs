// recipe: noclip-flight
// args: mode=s
// serves: world-commands
// returns: ok, flying, remote, standing, conscious, simulated, limbs, velocity, last, wind, height, torso, anchor, frame, protectedEars,
//          heart, turret, cannon, hit, snag, crystal, drone
// The fixtures exercise the native entry points without placing permanent structures on the map.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	var console = ConsoleScript.instance;
	if (!camera || !camera.body || !console) { return "{\"ok\":false}"; }
	var body = camera.body;
	var point = body.transform.position;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var actors = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl))
		as CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl;
	bool? heart = null, turret = null, cannon = null, hit = null, snag = null, crystal = null, drone = null;
	if (mode == "impact") {
		body.rb.velocity = Vector2.down * 90f;
		body.lastTimeStepVelocity = body.rb.velocity;
	}
	if (mode == "collapse") {
		body.consciousness = 0f;
		body.Ragdoll();
	}
	if (mode == "hazards") {
		var fixture = new GameObject("Temporary hazard checks");
		fixture.SetActive(false);
		fixture.transform.position = point + Vector3.up * 2f;
		try {
			var core = fixture.AddComponent<BlueHeart>();
			heart = (bool)HarmonyLib.AccessTools.PropertyGetter(typeof(BlueHeart), "canStartCutscene").Invoke(core, null);
			var ceiling = fixture.AddComponent<CeilingTurret>();
			ceiling.alwaysSee = true;
			var bridge = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType(
				"CasualtiesUnknownOnline.GameAdapter.PatchBridge", true);
			var property = HarmonyLib.AccessTools.Property(bridge, "CeilingTurret");
			var aim = property.PropertyType.GetMethod("ResolveCeilingTurretAim").Invoke(
				property.GetValue(null), new object[] { ceiling });
			turret = aim != null && (bool)aim.GetType().GetField("Item3").GetValue(aim);

			new GameObject("Muzzle").transform.SetParent(fixture.transform, false);
			var gun = fixture.AddComponent<SoundCannon>();
			var fields = HarmonyLib.Traverse.Create(gun);
			var update = HarmonyLib.AccessTools.Method(typeof(SoundCannon), "Update");
			fields.Field("checkTime").SetValue(-1f);
			update.Invoke(gun, null);
			cannon = fields.Field("charging").GetValue<bool>();
			fields.Field("charging").SetValue(true);
			fields.Field("chargeTime").SetValue(6f);
			var before = body.consciousness;
			update.Invoke(gun, null);
			hit = fields.Field("spent").GetValue<bool>() || body.consciousness < before;
		}
		finally { UnityEngine.Object.Destroy(fixture); }
	}
	if (mode == "targets") {
		var fixture = new GameObject("Temporary enemy checks");
		fixture.SetActive(false);
		fixture.transform.position = point + Vector3.up * 2f;
		try {
			var animal = fixture.AddComponent<CrystalEnemy>();
			crystal = (bool)HarmonyLib.AccessTools.PropertyGetter(typeof(CrystalEnemy), "close").Invoke(animal, null);
			var laser = fixture.AddComponent<LaserDroneScript>();
			var patches = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType(
				"CasualtiesUnknownOnline.GameAdapter.Patches.LaserDronePatches", true);
			drone = HarmonyLib.AccessTools.Method(patches, "ResolveTarget").Invoke(null, new object[] { laser }) != null;
		}
		finally { UnityEngine.Object.Destroy(fixture); }
	}
	if (mode == "plant") {
		var plant = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("grabberplant"), point - Vector3.up, Quaternion.identity);
		try {
			var grab = plant.GetComponent<GrabberPlant>();
			HarmonyLib.AccessTools.Method(typeof(GrabberPlant), "Start").Invoke(grab, null);
			HarmonyLib.AccessTools.Method(typeof(GrabberPlant), "Update").Invoke(grab, null);
			snag = HarmonyLib.Traverse.Create(grab).Field("grabBody").GetValue<Rigidbody2D>() != null;
		}
		finally { plant.SetActive(false); UnityEngine.Object.Destroy(plant); }
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, flying = console.noClip,
		remote = actors.RemotePlayers.Count == 1 && actors.RemotePlayers[0].NoClip,
		protectedEars = body.HasHearingProtection(), standing = body.standing, conscious = body.conscious, simulated = body.rb.simulated,
		limbs = System.Array.Exists(body.limbs, limb => limb.rb.simulated),
		velocity = body.rb.velocity.magnitude, last = body.lastTimeStepVelocity.magnitude, wind = camera.windSource.volume,
		height = point.y, torso = body.limbs[1].transform.position.y, anchor = console.noClipPos.y, frame = Time.frameCount,
		heart, turret, cannon, hit, snag, crystal, drone });
}))()
