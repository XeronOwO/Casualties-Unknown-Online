// recipe: guard-combat
// args: mode=s x=s y=s gun=s
// Create one laboratory guard outside the lab, with no other guards or nearby pistols.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = PlayerCamera.main.body;
	if (mode == "place") {
		var site = (Vector2)body.transform.position + new Vector2(16f, 2f);
		var obj = Utils.Create("guard", site, 0f);
		var staged = obj.GetComponent<GuardScript>();
		staged.noMelee = true;
		staged.blockMovementUntilMelee = true;
		staged.noShootRandomize = true;
		staged.shootTime = 90f;
	}
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var guards = UnityEngine.Object.FindObjectsOfType<GuardScript>();
	if (guards.Length == 0) return "{\"ok\":true,\"count\":0,\"pistols\":0,\"dead\":false}";
	var guard = guards[0];
	var entity = guard.GetComponent<BuildingEntity>();
	if (mode == "arm") {
		guard.shootTime = -1f;
		typeof(GuardScript).GetMethod("Update", flags).Invoke(guard, null);
	}
	if (mode == "line" || mode == "close") {
		// Keep the muzzle and the target inside one empty, unobstructed pocket.
		if (mode == "line") WorldGeneration.world.GenerateBlockCircle(guard.transform.position + Vector3.left * 4f, 8, 0, 1f, 1f, true, false, false);
		var target = (Vector2)guard.transform.position + Vector2.left * (mode == "line" ? 8f : 3f) + Vector2.up * 1.5f;
		body.rb.bodyType = RigidbodyType2D.Kinematic;
		body.transform.position = target;
		body.rb.position = target;
		body.rb.velocity = Vector2.zero;
		Physics2D.SyncTransforms();
	}
	if (mode == "swing") {
		guard.noMelee = false;
		typeof(GuardScript).GetField("meleeCooldown", flags).SetValue(guard, -1f);
	}
	if (mode == "fire") {
		var inv = System.Globalization.CultureInfo.InvariantCulture;
		var aim = new Vector2(float.Parse({{s:x}}, inv), float.Parse({{s:y}}, inv));
		var facing = (int)typeof(GuardScript).GetField("scale", flags).GetValue(guard);
		typeof(GuardScript).GetField("reticlePos", flags).SetValue(guard, aim);
		guard.barrel.right = (aim - (Vector2)guard.barrel.position).normalized * (float)facing;
		guard.Fire();
		guard.shootTime = 90f;
	}
	if (mode == "hit" || mode == "kill") {
		var before = entity.health;
		guard.hurtByPlayer = true;
		entity.health = mode == "kill" ? 0f : before - 300f;
		var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
		var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
		var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
		var sync = domains.GetType().GetField("WorldEventSync", flags).GetValue(domains);
		var report = sync.GetType().GetMethod("OnBuildingEntityDamaged", flags);
		report.Invoke(sync, new object[] { entity, before - entity.health, true, true, System.Enum.ToObject(report.GetParameters()[4].ParameterType, 0) });
	}
	var at = (Vector2)guard.transform.position;
	// The staged site is above a random cave. A dropped item can fall through
	// the cleared pocket while the member reconnects. Follow its real identity.
	var expected = {{s:gun}};
	var guns = UnityEngine.Object.FindObjectsOfType<Item>().Where(i => {
		if (i.id != "pistol") return false;
		if (Vector2.Distance(at, i.transform.position) < 10f) return true;
		var key = i.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		return key != null && key.Id.ToString() == expected;
	}).ToArray();
	var marker = guns.Length == 1 ? guns[0].GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>() : null;
	// The stock crouch animation changes the upper half of the collider in flight.
	// Aim inside the common lower half, and confirm this point belongs to the player.
	var center = body.transform.position + Vector3.down * 1.25f;
	var check = Physics2D.OverlapPoint(center, LayerMask.GetMask("Limb", "Body"));
	var ray = guard.barrel.right * (int)typeof(GuardScript).GetField("scale", flags).GetValue(guard);
	var aimPoint = (Vector2)typeof(GuardScript).GetField("reticlePos", flags).GetValue(guard);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, count = guards.Length, frame = Time.frameCount, overlap = check != null && check.GetComponentInParent<Body>() == body,
		aimX = aimPoint.x, aimY = aimPoint.y, muzzleX = guard.barrel.position.x, muzzleY = guard.barrel.position.y, dx = ray.x, dy = ray.y,
		targetX = center.x, targetY = center.y, fragments = body.limbs.Sum(l => l.shrapnel), skin = body.limbs.Sum(l => l.skinHealth), melee = guard.doingMelee, animal = entity.animal, permanent = entity.indestructible,
		x = at.x, y = at.y, health = entity.health, ammo = (int)typeof(GuardScript).GetField("ammo", flags).GetValue(guard),
		pistolId = marker != null ? marker.Id.ToString() : "0", gunY = guns.Length > 0 ? guns[0].transform.position.y : 0f,
		stun = (float)typeof(GuardScript).GetField("stun", flags).GetValue(guard), dead = (bool)typeof(GuardScript).GetField("didDie", flags).GetValue(guard), pistols = guns.Length });
}))()
