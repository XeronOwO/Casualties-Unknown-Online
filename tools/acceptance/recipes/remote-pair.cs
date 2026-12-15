// recipe: remote-pair
// args: mode=s ids=s
// serves: remote-item-pair
// returns: ok, id, slot, x, y, rows, cells, state, localized, original, chinese, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var ids = {{s:ids}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	if (mode == "toggle" || mode == "owner-label" || mode == "remote-label") {
		Item shown = null;
		var key = ulong.Parse(ids);
		if (mode == "remote-label") {
			var markerType = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId", true);
			var idField = markerType.GetField("Id", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			foreach (var button in UnityEngine.Object.FindObjectsOfType<InvButton>()) {
				if (button.itemImg == null || !button.itemImg.enabled) continue;
				var displayed = button.GetItem();
				var marker = displayed == null ? null : displayed.GetComponent(markerType);
				if (marker != null && (ulong)idField.GetValue(marker) == key) { shown = displayed; break; }
			}
		} else {
			CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(key, out shown);
			if (shown != null && !body.HoldingItem(shown)) shown = null;
		}
		if (shown == null || shown.id != "flashlight") return "{\"ok\":true,\"state\":-1}";
		var custom = shown.GetComponent<CustomItemBehaviour>();
		if (mode == "toggle") {
			body.UseItem(shown);
			return System.Text.Json.JsonSerializer.Serialize(new { ok = true, state = custom.state });
		}
		var state = custom.state;
		var token = new string[] { "itemoff", "itemhighlight", "itemlowlight", "itemstrobe" }[state];
		var original = shown.fullName;
		var localized = original.EndsWith(Locale.GetOther(token));
		if (!localized) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, state, localized, original });
		var previous = Locale.currentLang;
		var previousName = Locale.currentLangName;
		var chinese = "";
		try {
			Locale.currentLang = Newtonsoft.Json.JsonConvert.DeserializeObject<Language>(System.IO.File.ReadAllText(UnityEngine.Application.dataPath + "/Lang/zh-CN.json"));
			Locale.currentLangName = "zh-CN";
			custom.Update();
			chinese = shown.fullName;
			localized = custom.state == state && !string.IsNullOrEmpty(Locale.GetOther(token)) && chinese.EndsWith(Locale.GetOther(token));
		} finally { Locale.currentLang = previous; Locale.currentLangName = previousName; custom.Update(); }
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, state, localized = localized && shown.fullName == original, original, chinese });
	}
	if (mode != "read") {
		var slot = body.handSlot;
		if (body.HoldingItem(slot)) return "{\"ok\":false,\"error\":\"occupied-hand\"}";
		var kind = mode.Split('-')[0];
		if (kind != "bandage" && kind != "tweezers" && kind != "flashlight" && kind != "wrench" && kind != "smallbattery") return "{\"ok\":false}";
		var item = Utils.Create(kind, body.transform.position, 0f).GetComponent<Item>();
		if (kind == "flashlight") item.GetComponent<BatteryItem>().UnloadBattery(true);
		if (kind == "smallbattery") { item.condition = 0.375f; item.favourited = true; }
		if (kind == "bandage" || kind == "tweezers") item.condition = mode.EndsWith("-source") ? 0.75f : 0.5f;
		body.PickUpItem(item, slot, true);
		var marker = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		var id = marker == null ? "0" : marker.Id.ToString();
		return System.Text.Json.JsonSerializer.Serialize(new { ok = id != "0" && body.HoldingItem(item), id, slot,
			x = UnityEngine.Screen.width / 2, y = UnityEngine.Screen.height / 2 });
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var rows = new System.Collections.Generic.List<object>();
	var cells = new System.Collections.Generic.List<string>();
	for (var i = 0; i < body.slots.Length; i++) {
		var held = body.GetItem(i);
		if (held == null || held.id != "smallbattery") continue;
		var marker = held.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		cells.Add(marker == null ? "0" : marker.Id.ToString());
	}
	foreach (var key in ids.Split(',')) {
		var identity = ulong.Parse(key);
		var row = kernel.FindItem(identity);
		if (!row.HasValue) continue;
		var data = row.Value.Data;
		var cell = "";
		var starred = false;
		var capacity = 0f;
		foreach (var component in data.Components) {
			if (component.TypeName != "BatteryItem") continue;
			foreach (var field in component.Fields) {
				if (field.Name == "batteryType") cell = field.StringValue ?? "";
				if (field.Name == "batteryWasFavourited") starred = field.BoolValue;
				if (field.Name == "maxCharge") capacity = field.FloatValue;
			}
		}
		Item scene;
		var local = CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(identity, out scene) && body.HoldingItem(scene);
		var live = local ? scene.battery : null;
		var at = -1;
		if (local) for (var i = 0; i < body.slots.Length; i++) if (body.GetItem(i) == scene) at = i;
		rows.Add(new { id = key, owner = row.Value.Location.Owner.Value.ToString(), place = row.Value.Location.Kind.ToString(),
			type = row.Value.Identity.DefinitionId, fill = data.Condition, favourite = data.Favourited, cell, starred, capacity,
			local, at, liveFill = local ? scene.condition : -1f, liveFavourite = local && scene.favourited, liveCell = live == null ? "" : live.batteryType ?? "",
			liveStarred = live != null && live.batteryWasFavourited, liveCapacity = live == null ? 0f : live.maxCharge });
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, rows, cells });
}))()
