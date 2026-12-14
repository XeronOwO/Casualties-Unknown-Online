// recipe: shared-machine
// args: mode=s machine=s x=n y=n amount=n bag=n
// serves: battery-charger, scrap-eater
// returns: ok, x, y, id, nested, amount, error
// Only the host stages buildings. The operator uses a held item or a direct child of a carried bag.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var machine = {{s:machine}};
	var pos = new UnityEngine.Vector2((float)({{n:x}}), (float)({{n:y}}));
	var amount = (float)({{n:amount}});
	var nested = (int)({{n:bag}}) == 1;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var charger = machine == "rechargingstation";
	if (mode == "stage") {
		var session = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl)) as CasualtiesUnknownOnline.Runtime.Session.ISessionControl;
		if (session.Role.ToString() != "Host") return "{\"ok\":false,\"error\":\"host-only\"}";
		pos.x = UnityEngine.Mathf.Floor(body.transform.position.x) + pos.x + 0.125f;
		pos.y = UnityEngine.Mathf.Floor(body.transform.position.y) + pos.y + 0.125f;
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
	if (mode != "use" || body.HoldingItem(body.handSlot)) return "{\"ok\":false,\"error\":\"need-free-hand\"}";
	var material = charger ? "smallbattery" : "scrapmetal";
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
	if (charger) station.GetComponent<BatteryRecharger>().OnUse();
	else station.GetComponent<ScrapEaterScript>().OnUse();
	if (id == 0 && item != null) {
		identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (identity != null) id = identity.Id;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = id != 0, machine, material, amount, nested, id = id.ToString() });
}))()
