// recipe: remote-liquid
// args: mode=s source=s target=s
// serves: remote-liquid
// returns: ok, id, slot, capacity, x, y, picker, ml, label, bottles, visible, water, milk, total, description, intelligence, minimum, warning, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var source = ulong.Parse({{s:source}});
	var target = ulong.Parse({{s:target}});
	var camera = PlayerCamera.main;
	if (camera == null || camera.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var body = camera.body;
	if (mode == "source" || mode == "target" || mode == "fractional") {
		var slot = body.handSlot;
		if (body.HoldingItem(slot)) return "{\"ok\":false,\"error\":\"hand-not-empty\"}";
		var bottle = Utils.Create("waterbottle", body.transform.position, 0f).GetComponent<Item>();
		var contents = bottle.GetComponent<WaterContainerItem>();
		var capacity = contents.Capacity;
		contents.DrainAll();
		if (mode == "fractional") {
			contents.AddLiquid("water", 17.9f);
			contents.AddLiquid("milk", 7.8f);
		} else {
			contents.AddLiquid("water", capacity * (mode == "source" ? 0.75f : 0.5f));
			if (mode == "source") contents.AddLiquid("milk", capacity * 0.25f);
		}
		body.PickUpItem(bottle, slot, true);
		var marker = bottle.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		var id = marker == null ? "0" : marker.Id.ToString();
		return System.Text.Json.JsonSerializer.Serialize(new { ok = id != "0" && body.HoldingItem(bottle) && capacity > 0f, id, slot, capacity,
			x = UnityEngine.Screen.width / 2, y = UnityEngine.Screen.height / 2 });
	}
	if (mode == "owner-hover" || mode == "remote-hover") {
		Item shown = null;
		if (mode == "owner-hover") {
			CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(source, out shown);
			if (shown != null && !body.HoldingItem(shown)) shown = null;
		} else {
			var adapter = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
			var marker = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId", true);
			var field = marker.GetField("Id", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			foreach (var button in UnityEngine.Object.FindObjectsOfType<InvButton>()) {
				if (button.itemImg == null || !button.itemImg.enabled) continue;
				var displayed = button.GetItem();
				if (displayed == null) continue;
				var identity = displayed.GetComponent(marker);
				if (identity == null || (ulong)field.GetValue(identity) != source) continue;
				shown = displayed;
				break;
			}
		}
		var live = shown == null ? null : shown.GetComponent<WaterContainerItem>();
		if (live == null) return "{\"ok\":true,\"visible\":false}";
		var description = PlayerCamera.ItemHoverDescription(shown).Item2;
		var minimum = shown.Stats.rec.min;
		var warning = Locale.GetOther("unknownobjectwarning").Replace("<>", minimum.ToString());
		var water = 0f;
		var milk = 0f;
		foreach (var part in live.stack) {
			if (part.liquidId == "water") water += part.amount;
			if (part.liquidId == "milk") milk += part.amount;
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, visible = true, water, milk,
			total = live.CurrentTotal, capacity = live.Capacity, description, intelligence = body.skills.INT, minimum, warning });
	}
	var picker = LiquidTransfer.instance;
	if (mode == "half" || mode == "finish") {
		if (picker == null) return "{\"ok\":false,\"error\":\"no-picker\"}";
		if (mode == "half") picker.amount = 0.5f;
		else picker.Finish();
		return "{\"ok\":true}";
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var bottles = new System.Collections.Generic.List<object>();
	foreach (var itemId in new ulong[] { source, target }) {
		var row = kernel.FindItem(itemId);
		if (!row.HasValue) continue;
		var water = 0f;
		var milk = 0f;
		foreach (var part in row.Value.Data.Liquids) {
			if (part.LiquidId == "water") water += part.Amount;
			if (part.LiquidId == "milk") milk += part.Amount;
		}
		Item scene;
		var held = CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(itemId, out scene) && scene.GetComponentInParent<Body>() == body;
		var bag = held && scene.transform.parent != null ? scene.transform.parent.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>() : null;
		var live = held ? scene.GetComponent<WaterContainerItem>() : null;
		var liveWater = 0f;
		var liveMilk = 0f;
		if (live != null) foreach (var part in live.stack) {
			if (part.liquidId == "water") liveWater += part.amount;
			if (part.liquidId == "milk") liveMilk += part.amount;
		}
		bottles.Add(new { id = itemId.ToString(), owner = row.Value.Location.Owner.Value.ToString(), kind = row.Value.Location.Kind.ToString(),
			parent = row.Value.Location.ParentItemId.ToString(), liveParent = bag == null ? "0" : bag.Id.ToString(),
			water, milk, held, liveWater, liveMilk, fill = row.Value.Data.Condition, liveFill = held ? scene.condition : 0f,
			weight = held ? scene.totalWeight : 0f, fullWeight = held ? scene.Stats.weight : 0f, total = live == null ? 0f : live.CurrentTotal });
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, picker = picker != null, ml = picker == null ? 0f : picker.ml,
		label = picker == null ? "" : picker.amountText.text, bottles });
}))()
