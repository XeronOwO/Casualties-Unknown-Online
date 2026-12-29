// recipe: remote-bag
// args: mode=s count=n ids=s
// serves: remote-container-transfer
// returns: ok, id, slot, children, x, y, rows, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var count = (int)({{n:count}});
	var ids = {{s:ids}};
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	if (mode == "fill") {
		var slot = body.handSlot;
		var spare = slot == 0 ? 1 : 0;
		if (body.HoldingItem(slot) || body.HoldingItem(spare) || count < 0 || count > 5) return "{\"ok\":false,\"error\":\"bad-setup\"}";
		var bag = Utils.Create("duffelbag", body.transform.position, 0f).GetComponent<Item>();
		body.PickUpItem(bag, slot, true);
		var parent = bag.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		var children = new System.Collections.Generic.List<string>();
		for (var i = 0; i < count; i++) {
			var child = Utils.Create("bandage", body.transform.position, 0f).GetComponent<Item>();
			child.condition = 1f;
			body.PickUpItem(child, spare, true);
			var marker = child.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			if (!body.HoldingItem(child) || marker == null || marker.Id == 0 || !bag.container.CanHoldItem(child)) return "{\"ok\":false,\"error\":\"cannot-fill\"}";
			bag.container.LoadItem(child);
			if (child.transform.parent != bag.transform) return "{\"ok\":false,\"error\":\"load-refused\"}";
			children.Add(marker.Id.ToString());
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = body.GetItem(slot) == bag && parent != null && parent.Id != 0,
			id = parent.Id.ToString(), slot, children, x = UnityEngine.Screen.width / 2, y = UnityEngine.Screen.height / 2 });
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var rows = new System.Collections.Generic.List<object>();
	foreach (var key in ids.Split(',')) {
		var id = ulong.Parse(key);
		var row = kernel.FindItem(id);
		if (!row.HasValue) continue;
		Item scene;
		var local = CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(id, out scene) && scene.GetComponentInParent<Body>() == body;
		var at = -1;
		var contents = new System.Collections.Generic.List<string>();
		if (local && body.HoldingItem(scene)) {
			for (var i = 0; i < body.slots.Length; i++) if (body.GetItem(i) == scene) at = i;
			foreach (UnityEngine.Transform entry in scene.transform) {
				if (entry.GetComponent<Item>() == null) continue;
				var marker = entry.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
				contents.Add(marker == null ? "0" : marker.Id.ToString());
			}
		}
		var location = row.Value.Location;
		rows.Add(new { id = key, owner = location.Owner.Value.ToString(), place = location.Kind.ToString(), parent = location.ParentItemId.ToString(),
			condition = row.Value.Data.Condition, revision = row.Value.Revision, local, at, contents });
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, rows });
}))()
