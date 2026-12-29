// recipe: player-combat
// args: mode=s type=s x=n y=n
// serves: pvp
// returns: ok, enabled, x, y, hand, cooldown, meter, condition, wounds, stamina, reason
// In an isolated run, equip a provided item, aim and use the native action.
// "repeat" attempts an immediate second strike with the other hand.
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
	} else if (mode == "swing" || mode == "repeat") {
		b.targetLookPos = aim;
		b.UseItemInHand();
		first = b.stamina;
		var rows = new System.Collections.Generic.List<string>();
		data.SetData(key,rows);
		System.Collections.IEnumerator Observe() {
			var end = Time.realtimeSinceStartup + 5f;
			var last = -1f;
			while (Time.realtimeSinceStartup < end && cam && b && rows.Count < 18) {
				yield return null;
				var value = cam.waitImage.fillAmount;
				if (Mathf.Abs(value - last) >= 0.1f || b.attackCooldown <= 0f) {
					rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
						"{0:F3} remaining {1:F2} fill {2:F1} rotation {3} visible",b.attackCooldown,value,b.attackRot,
						cam.waitImage.isActiveAndEnabled && cam.waitBackImage.enabled));
					last = value;
				}
				if (b.attackCooldown <= 0f) break;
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
		gun.transform.right = (b.isRight ? 1 : -1) * (aim - gun.barrel.position).normalized;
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
		before,first,b.stamina, cooldown=b.attackCooldown, meter=cam.lastAttackCool, fill=cam.waitImage.fillAmount, b.attackRot, pellets, wounds};
	return System.Text.Json.JsonSerializer.Serialize(frame);
}))()
