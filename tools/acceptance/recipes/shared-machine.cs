// recipe: shared-machine
// args: mode=s machine=s x=n y=n amount=n bag=n tracked=s
// serves: battery-charger, battery-charger-gift, scrap-eater, machine-continue
// returns: ok, x, y, sites, id, nested, amount, remaining, ready, held, owner, error
// Only the host stages buildings. The operator uses a held item or a direct child of a carried bag.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var machine = {{s:machine}};
	var pos = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
	var amount = (float)({{n:amount}});
	var tracked = ulong.Parse({{s:tracked}});
	var nested = (int)({{n:bag}}) == 1;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var charger = machine == "rechargingstation";
	if (mode == "sites") {
		var occupied = new System.Collections.Generic.HashSet<UnityEngine.Vector2>();
		foreach (var previous in UnityEngine.Object.FindObjectsOfType<BatteryRecharger>(true)) occupied.Add(previous.transform.position);
		var origin = (UnityEngine.Vector2)body.transform.position;
		var ground = UnityEngine.LayerMask.GetMask("Ground");
		var sites = new System.Collections.Generic.List<string>();
		foreach (var dy in new int[] { 0, 1, -1, 2, -2 }) {
			foreach (var dx in new int[] { 0, -1, 1, -2, 2, -3, 3 }) {
				var candidate = pos + new UnityEngine.Vector2(dx, dy);
				if (occupied.Contains(candidate) || UnityEngine.Vector2.Distance(origin, candidate) > 5f) continue;
				if (UnityEngine.Physics2D.OverlapBox(candidate, new UnityEngine.Vector2(2f, 1.6f), 0f, ground)) continue;
				if (UnityEngine.Physics2D.Linecast(origin, candidate, ground)) continue;
				sites.Add(System.FormattableString.Invariant($"{candidate.x:R},{candidate.y:R}"));
			}
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, sites });
	}
	if (mode == "stage") {
		var session = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl)) as CasualtiesUnknownOnline.Runtime.Session.ISessionControl;
		if (session.Role.ToString() != "Host") return "{\"ok\":false,\"error\":\"host-only\"}";
		var created = Utils.Create(machine, pos, 0f);
		if (created == null || created.GetComponent<BuildingEntity>() == null) return "{\"ok\":false,\"error\":\"missing-building\"}";
		if (!charger) {
			Utils.Create("scrapeater", pos + new UnityEngine.Vector2(0.25f, 0f), 0f);
			Utils.Create("reinforceddoor", pos + new UnityEngine.Vector2(0f, 1.5f), 0f);
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, machine, x = pos.x, y = pos.y });
	}
	BuildingEntity station = null;
	foreach (var building in UnityEngine.Object.FindObjectsOfType<BuildingEntity>(true)) {
		if (building.id != machine || (UnityEngine.Vector2)building.transform.position != pos) continue;
		if (station != null) return "{\"ok\":false,\"error\":\"duplicate-station\"}";
		station = building;
	}
	if (station == null) return "{\"ok\":false,\"error\":\"station-missing\"}";
	if (mode == "take") {
		var items = (Item[])typeof(BatteryRecharger).GetField("items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(station.GetComponent<BatteryRecharger>());
		var first = items[0];
		if (first == null) return "{\"ok\":false,\"error\":\"empty-socket\"}";
		var taking = first.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>().Id;
		for (var i = 0; i < body.slots.Length; i++) {
			if (body.HoldingItem(i) || !body.slots[i].canPickUp) continue;
			body.PickUpItem(first, i, false);
			break;
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = body.HoldingItem(first), id = taking.ToString(), distance = UnityEngine.Vector2.Distance(body.transform.position, pos) });
	}
	var material = charger ? "smallbattery" : "scrapmetal";
	if (mode == "check") {
		var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
		var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
		var row = kernel.FindItem(tracked);
		var carried = row.HasValue && row.Value.Location.Kind.ToString() == "Carried" && row.Value.Identity.DefinitionId == material;
		var owner = carried ? row.Value.Location.Owner.Value.ToString() : "0";
		var hand = body.GetItem(body.handSlot);
		var marker = hand == null ? null : hand.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = carried, owner, held = marker != null && marker.Id == tracked });
	}
	if (mode == "stow" || mode == "fill") {
		var hand = body.GetItem(body.handSlot);
		if (!charger || hand == null || hand.id != material) return "{\"ok\":false,\"error\":\"wrong-hand\"}";
		var idToStow = hand.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>().Id;
		if (mode == "stow") {
			var pouch = Utils.Create("trashbag", body.transform.position, 0f).GetComponent<Item>();
			body.PickUpItem(pouch, 1 - body.handSlot, true);
			if (!body.HoldingItem(pouch) || !pouch.container.CanHoldItem(hand)) return "{\"ok\":false,\"error\":\"cannot-stow\"}";
			pouch.container.LoadItem(hand);
			return System.Text.Json.JsonSerializer.Serialize(new { ok = hand.transform.parent == pouch.transform, id = idToStow.ToString(), nested = true });
		}
		body.DropItem(hand);
		for (var slot = 0; slot < body.slots.Length; slot++) {
			if (body.HoldingItem(slot)) continue;
			body.PickUpItem(Utils.Create("bandage", body.transform.position, 0f).GetComponent<Item>(), slot, true);
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = !body.HoldingItem(hand) && body.FirstEmptySlot() == null, id = idToStow.ToString() });
	}
	if (mode == "compete") {
		var hand = body.GetItem(body.handSlot);
		if (hand == null || hand.id != material) return "{\"ok\":false,\"error\":\"wrong-hand\"}";
		var competing = hand.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>().Id;
		float remaining = 0f;
		if (charger) {
			var stationScript = station.GetComponent<BatteryRecharger>();
			var slots = (Item[])typeof(BatteryRecharger).GetField("items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(stationScript);
			foreach (var slot in slots) if (slot == null) remaining++;
			stationScript.OnUse();
		} else {
			var eater = station.GetComponent<ScrapEaterScript>();
			remaining = ScrapEaterScript.target - eater.scrapAmount;
			eater.OnUse();
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = competing != 0, id = competing.ToString(), remaining });
	}
	if (mode == "prepare" && body.HoldingItem(body.handSlot) && !body.HoldingItem(1 - body.handSlot)) PlayerCamera.main.SwitchHands();
	if ((mode != "use" && mode != "prepare") || body.HoldingItem(body.handSlot)) return "{\"ok\":false,\"error\":\"need-free-hand\"}";
	var item = Utils.Create(material, body.transform.position, 0f).GetComponent<Item>();
	item.condition = amount;
	body.PickUpItem(item, body.handSlot, true);
	if (!body.HoldingItem(item)) return "{\"ok\":false,\"error\":\"pickup-failed\"}";
	if (nested) {
		var bag = Utils.Create("trashbag", body.transform.position, 0f).GetComponent<Item>();
		for (var i = 0; i < body.slots.Length; i++) {
			if (body.HoldingItem(i)) continue;
			body.PickUpItem(bag, i, true);
			break;
		}
		var container = bag.GetComponent<Container>();
		if (!body.HoldingItem(bag) || !container.CanHoldItem(item)) return "{\"ok\":false,\"error\":\"cannot-fill-bag\"}";
		container.LoadItem(item);
		if (item.transform.parent != bag.transform) return "{\"ok\":false,\"error\":\"load-failed\"}";
	}
	Item selected;
	if (!body.FindByIdThorough(material, out selected) || selected != item) return "{\"ok\":false,\"error\":\"wrong-material\"}";
	var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
	var id = identity == null ? 0UL : identity.Id;
	if (mode == "use") {
		if (charger) station.GetComponent<BatteryRecharger>().OnUse();
		else station.GetComponent<ScrapEaterScript>().OnUse();
	}
	if (id == 0 && item != null) {
		identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (identity != null) id = identity.Id;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = id != 0, machine, material, amount, nested, id = id.ToString() });
}))()
