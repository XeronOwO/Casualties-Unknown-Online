// recipe: trap-contact
// args: mode=s prefab=s instance=n key=s
// returns: ok, found, instance, key, health, cooldown, pieces, skin, standing, shock, time, hitSprite, velocity, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var prefab = {{s:prefab}};
	var instance = (int){{n:instance}};
	var key = {{s:key}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	if (mode == "stage") {
		var placed = Utils.Create(prefab, body.transform.position + new Vector3(7f, 0f, 0f), 0f);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, instance = placed.GetInstanceID() });
	}
	var found = 0;
	BuildingEntity build = null;
	foreach (var stamp in UnityEngine.Object.FindObjectsOfType<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>(true)) {
		if (instance != 0 && stamp.gameObject.GetInstanceID() != instance) continue;
		var id = stamp.Id + "/" + stamp.CreatorSteamId + "/" + stamp.CreationSequence;
		if (key.Length > 0 && key != id) continue;
		key = id;
		found++;
		build = stamp.GetComponent<BuildingEntity>();
	}
	if (found != 1 || build == null) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found });
	if (mode == "cleanup") {
		build.gameObject.AddComponent<CasualtiesUnknownOnline.GameAdapter.World.RemoteEntityDeath>();
		build.indestructible = false;
		build.health = 0f;
		return "{\"ok\":true}";
	}
	var cactus = build.GetComponent<CactusScript>();
	var fence = build.GetComponent<BarbedFence>();
	var pad = build.GetComponent<JumpPadScript>();
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var crystal = build.GetComponent<CrystalBehaviour>();
	CrystalEffect electric = null;
	if (crystal != null) {
		// Give both staged copies the same effect instead of relying on a layer-eight roll.
		var field = typeof(CrystalBehaviour).GetField("effects", flags);
		var effects = (System.Collections.Generic.List<CrystalEffect>)field.GetValue(crystal);
		if (effects == null || effects.Count == 0) {
			var type = typeof(CrystalEffect).Assembly.GetType("CrystalElectric", true);
			electric = (CrystalEffect)System.Activator.CreateInstance(type, true);
			electric.crystal = crystal;
			field.SetValue(crystal, new System.Collections.Generic.List<CrystalEffect> { electric });
			electric.Start();
		} else electric = effects[0];
		if (mode == "touch") electric.Touched(body.gameObject);
	}
	var footHits = 0;
	if (mode == "touch" && fence != null) {
		var touch = typeof(BarbedFence).GetMethod("OnTriggerEnter2D", flags);
		foreach (var index in new[] {11, 14}) {
			var foot = body.limbs[index];
			var before = foot.skinHealth;
			touch.Invoke(fence, new object[] {foot.GetComponent<Collider2D>()});
			if (foot.skinHealth < before) footHits++;
		}
	}
	if ((mode == "touch" || mode == "knock") && (pad != null || cactus != null)) {
		var box = build.GetComponent<BoxCollider2D>().bounds;
		if (pad != null) {
			body.Ragdoll();
			Physics2D.SyncTransforms();
			var foot = body.limbs[11].GetComponent<Collider2D>().bounds;
			var delta = new Vector2(box.center.x - foot.center.x, box.max.y - foot.min.y - 0.05f);
			foreach (var part in body.limbs) {
				part.rb.position += delta;
				part.rb.velocity = Vector2.down;
				part.rb.WakeUp();
			}
		} else {
			if (mode == "touch") {
				var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
				System.Type watcher = null;
				for (var i = assemblies.Length - 1; i >= 0 && watcher == null; i--) {
					try { watcher = System.Array.Find(assemblies[i].GetTypes(), t => t.Name == "AcceptanceCactusDeparture"); } catch { continue; }
				}
				if (watcher == null) return "{\"ok\":false,\"error\":\"no-cactus-departure\"}";
				watcher.GetMethod("Arm").Invoke(null, new object[] { body, build });
			}
			var standing = body.GetComponent<BoxCollider2D>().bounds;
			// Gravity keeps the standing collider on the surface for the native Stay callback.
			body.rb.position += new Vector2(box.center.x - standing.center.x, box.max.y - standing.min.y + 0.08f);
			body.rb.velocity = Vector2.down;
			body.rb.WakeUp();
		}
		Physics2D.SyncTransforms();
	}
	if (mode == "extract") {
		var limb = System.Array.Find(body.limbs, l => l.shrapnel == 1);
		if (limb == null || MinigameBase.main.currentMinigame != null) return "{\"ok\":false,\"error\":\"no-free-spine\"}";
		MinigameBase.main.StartMinigame(new ShrapnelMinigame(limb, false), null);
	}
	var cooldown = cactus != null ? 0.5f - (Time.time - (float)typeof(CactusScript).GetField("lastHit", flags).GetValue(cactus))
		: electric != null ? (float)electric.GetType().GetField("cooldown", flags).GetValue(electric)
		: fence != null ? (float)typeof(BarbedFence).GetField("soundPlayCooldown", flags).GetValue(fence)
		: (float)typeof(JumpPadScript).GetField("cooldown", flags).GetValue(pad);
	var skin = 0f;
	var pieces = 0;
	var velocity = 0f;
	foreach (var part in body.limbs) {
		skin += part.skinHealth;
		pieces += part.shrapnel;
		velocity = Mathf.Max(velocity, part.rb.velocity.y);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found, key, health = build.health, cooldown, pieces, skin, footHits, body.standing,
		body.shock, time = Time.time, hitSprite = fence != null && fence.GetComponent<SpriteRenderer>().sprite == fence.hitSprite, velocity,
		x = build.transform.position.x, y = build.transform.position.y, bx = body.transform.position.x, by = body.transform.position.y });
}))()
