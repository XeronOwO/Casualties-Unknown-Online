// recipe: player-combat
// args: mode=s type=s x=n y=n
// serves: pvp
// returns: ok, enabled, x, y, hand, cooldown, meter, condition, wounds, stamina, reason
// In an isolated run, equip a provided item, aim and use the native action.
// "repeat" attempts an immediate second strike with the other hand.
// "gap" tries the held weapon again 0.4 game seconds into machete recovery.
// "hold" places a summoned spider in the firing lane on the isolated host.
// "targets" reads native damageable objects within 12 units of the supplied point.
// "fire" runs the real firearm discharge including each individual pellet.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var type = {{s:type}};
	var cam = PlayerCamera.main;
	var b = cam == null ? null : cam.body;
	if (!b) return "{\"ok\":false,\"reason\":\"missing-body\"}";
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var combat = (CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.PlayerCombat)
		services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.PlayerCombat));
	var data = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.combat-recovery";
	if (mode == "frames") {
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true, frames=data.GetData(key) as System.Collections.Generic.List<string>});
	}
	var slot = mode == "offhand" ? 1 - b.handSlot : b.handSlot;
	var before = b.stamina;
	var first = before;
	var aim = new UnityEngine.Vector3((float){{n:x}}, (float){{n:y}}, 0f);
	if (mode == "hold") {
		foreach (var spider in UnityEngine.Object.FindObjectsOfType<SpiderHandler>()) {
			var target = spider.GetComponent<BuildingEntity>();
			if (!target || target.id != type || !target.animal || target.health < 1f ||
				target.GetComponent("CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation") == null) continue;
			var rb = spider.GetComponent<Rigidbody2D>();
			rb.constraints = RigidbodyConstraints2D.FreezeAll;
			rb.position = aim;
			spider.transform.position = aim;
			return System.Text.Json.JsonSerializer.Serialize(new {ok=true, target.id, target.health});
		}
		return "{\"ok\":false,\"reason\":\"no-summoned-spider\"}";
	}
	if (mode == "targets") {
		var targets = new System.Collections.Generic.List<object>();
		foreach (var target in UnityEngine.Object.FindObjectsOfType<BuildingEntity>()) {
			var pos = target.transform.position;
			if (Vector2.Distance(pos, aim) > 12f || target.cantHit) continue;
			var col = target.GetComponent<Collider2D>();
			var point = col ? col.bounds.center : pos;
			targets.Add(new {target.id, target.health, target.animal, target.indestructible, point.x, point.y,
				layer=LayerMask.LayerToName(target.gameObject.layer), enabled=col && col.enabled});
		}
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true, targets});
	}
	if (mode == "equip" || mode == "offhand") {
		var found = -1;
		for (int i=0;i<b.slots.Length;i++) {
			if (b.GetItem(i) && b.GetItem(i).id == type) { found=i; break; }
		}
		if (found < 0) return "{\"ok\":false,\"reason\":\"not-carried\"}";
		if (found != slot) b.SwapSlots(found,slot);
	}
	var item = b.GetItem(slot);
	if (mode != "read" && type != "" && (!item || type != item.id))
		return "{\"ok\":false,\"reason\":\"wrong-hand\"}";
	var pre = item ? item.condition : 0;
	var pellets = 0;
	object shot = null;
	if (mode == "draw") {
		System.Collections.IEnumerator Draw() {
			var elapsed = 0f;
			var end = Time.realtimeSinceStartup + 6f;
			while (b && item && b.GetItem(slot) == item && elapsed < 1.6f && Time.realtimeSinceStartup < end) {
				yield return null;
				b.targetLookPos = aim;
				b.UseItemInHand();
				elapsed += Time.deltaTime;
			}
		}
		cam.StartCoroutine(Draw());
	} else if (mode == "swing" || mode == "repeat" || mode == "gap") {
		b.targetLookPos = aim;
		b.UseItemInHand();
		first = b.stamina;
		var rows = new System.Collections.Generic.List<string>();
		data.SetData(key,rows);
		System.Collections.IEnumerator Observe() {
			var end = Time.realtimeSinceStartup + 5f;
			var last = -1f;
			var started = Time.time;
			var tryAgain = mode == "gap";
			while (Time.realtimeSinceStartup < end && cam && b && rows.Count < 18) {
				yield return null;
				if (tryAgain && Time.time - started >= 0.4f) {
					tryAgain = false;
					var remaining = b.attackCooldown;
					var wear = item ? item.condition : 0f;
					var stamina = b.stamina;
					b.targetLookPos = aim;
					b.UseItemInHand();
					rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
						"repeat at {0:F3}, cooldown {1:F3} to {2:F3}, condition {3:F7} to {4:F7}, stamina {5:F3} to {6:F3}",
						Time.time - started, remaining, b.attackCooldown, wear, item ? item.condition : 0f, stamina, b.stamina));
				}
				var value = cam.waitImage.fillAmount;
				if (Mathf.Abs(value - last) >= 0.1f || b.attackCooldown <= 0f && !tryAgain) {
					rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
						"{0:F3} remaining {1:F2} fill {2:F1} rotation {3} visible",b.attackCooldown,value,b.attackRot,
						cam.waitImage.isActiveAndEnabled && cam.waitBackImage.enabled));
					last = value;
				}
				if (b.attackCooldown <= 0f && !tryAgain) break;
			}
		}
		cam.StartCoroutine(Observe());
		if (mode == "repeat") {
			b.handSlot = 1 - slot;
			try { b.UseItemInHand(); } finally { b.handSlot = slot; }
		}
	} else if (mode == "fire") {
		var gun = item.GetComponent<GunScript>();
		if (!gun) return "{\"ok\":false,\"reason\":\"not-gun\"}";
		// Rotating the grip moves the muzzle. Align the barrel before native spread.
		var facing = b.isRight ? 1 : -1;
		for (var i=0; i<4; i++) {
			gun.transform.right = facing * (aim - gun.barrel.position).normalized;
		}
		var muzzle = gun.barrel.position;
		var ray = facing * gun.transform.right;
		var obstacle = Physics2D.Raycast(muzzle, ray, 200f, LayerMask.GetMask("Ground", "Descriptor"));
		shot = new {muzzle.x, muzzle.y, dx=ray.x, dy=ray.y, spread=gun.verticalSpread, gun.animalDamage, gun.structureDamage,
			obstacle=obstacle ? obstacle.collider.name : "", tx=obstacle.point.x, ty=obstacle.point.y};
		pellets = gun.shotsPerFire;
		gun.Fire(false);
	} else if (mode == "power") {
		if (!item.battery || item.battery.hasBattery) return "{\"ok\":false,\"reason\":\"battery\"}";
		var cell = Utils.Create("mediumbattery", b.transform.position, 0f).GetComponent<Item>();
		cell.condition = 1f;
		item.battery.LoadBattery(cell);
	}
	var wounds = new System.Collections.Generic.List<object>();
	for (int i=0;i<b.limbs.Length;i++) {
		var l = b.limbs[i];
		if (l && (l.skinHealth < 99.99f || l.muscleHealth < 99.99f || l.bleedAmount > 0.01f || l.shrapnel > 0))
			wounds.Add(new {i, skin=l.skinHealth, muscle=l.muscleHealth, bleed=l.bleedAmount, l.shrapnel, l.broken, armour=l.GetArmorReduction()});
	}
	var p=b.transform.position;
	var h=b.limbs[1].transform.position;
	var frame = new {ok=true, enabled=combat.Enabled, p.x,p.y, hx=h.x,hy=h.y, b.isRight,b.alive,b.standing,b.conscious,b.consciousness,
		slot, hand=item ? item.id : "", pre, condition=item ? item.condition : 0f, charge=item && item.battery ? item.battery.GetCharge() : 0f,
		before,first,b.stamina, cooldown=b.attackCooldown, meter=cam.lastAttackCool, fill=cam.waitImage.fillAmount, b.attackRot, pellets, shot, wounds};
	return System.Text.Json.JsonSerializer.Serialize(frame);
}))()
