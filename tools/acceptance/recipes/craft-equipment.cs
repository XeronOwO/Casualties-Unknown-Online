// recipe: craft-equipment
// args: mode=s gear=s part=s
// serves: casualtiescraft-integration
// returns: ok, type, id, worn, charge, battery, weight, multiplier, contents, conscious, shock, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var gear = {{s:gear}};
	var part = {{s:part}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	Item target = null;
	Item child = null;
	foreach (var item in body.GetAllItemsThorough()) {
		if (item.id == gear) target = item;
		if (item.id == part && body.HoldingItem(item)) child = item;
	}
	if (target == null) return "{\"ok\":false,\"error\":\"missing-gear\"}";
	if (mode == "wear") {
		var old = body.GetWearableBySlotID(target.Stats.wearSlotId);
		if (old != null && old != target) body.DropWearable(old);
		body.WearWearable(target);
	} else if (mode == "load") {
		if (child == null || target.container == null || !target.container.CanHoldItem(child)) return "{\"ok\":false,\"error\":\"cannot-load\"}";
		target.container.LoadItem(child);
		if (child.transform.parent != target.transform) return "{\"ok\":false,\"error\":\"load-refused\"}";
	} else if (mode == "power") {
		if (child == null || target.battery == null || target.battery.hasBattery) return "{\"ok\":false,\"error\":\"cannot-power\"}";
		child.condition = 0.5f;
		target.battery.LoadBattery(child);
		if (!target.battery.hasBattery) return "{\"ok\":false,\"error\":\"battery-refused\"}";
	} else if (mode == "blackout" && gear == "mindrebootdevice" && body.HasWearable(target)) {
		body.consciousness = 0f;
	} else if (mode != "read") {
		return "{\"ok\":false,\"error\":\"bad-mode\"}";
	}
	var contents = new System.Collections.Generic.List<object>();
	foreach (UnityEngine.Transform entry in target.transform) {
		var held = entry.GetComponent<Item>();
		if (held != null) contents.Add(new { type = held.id, condition = held.condition, weight = held.totalWeight, visible = held.GetComponent<UnityEngine.SpriteRenderer>().enabled });
	}
	var marker = target.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
	return System.Text.Json.JsonSerializer.Serialize(new { ok = mode != "wear" || body.HasWearable(target), type = target.id, id = marker == null ? "" : marker.Id.ToString(),
		worn = body.HasWearable(target), charge = target.condition, battery = target.battery != null && target.battery.hasBattery, weight = target.totalWeight,
		multiplier = target.container == null ? 1f : target.container.encumberanceMult, contents, conscious = body.conscious, shock = body.shock });
}))()
