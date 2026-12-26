// recipe: carton-hand
// args: mode=s id=s slot=n
// returns: ok, ready, id, slot, offset, center, angle, simulated, drawn, error
// Select a free box by identity after the first pickup. Feed an old position through
// the normal receive event after the world copy has already entered a slot.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = PlayerCamera.main.body;
	var slot = (int)({{n:slot}});
	var expected = ulong.Parse({{s:id}});
	Item item = null;
	if (expected != 0) {
		CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(expected, out item);
	} else if (mode == "held") {
		item = body.GetItem(slot);
	} else {
		var distance = 9.9f;
		foreach (var candidate in Item.allItems) {
			if (!candidate || candidate.id != "box" || candidate.transform.parent) { continue; }
			var current = UnityEngine.Vector2.Distance(candidate.transform.position, body.transform.position);
			if (current >= distance || !body.DoPickupCheck(candidate, true)) { continue; }
			item = candidate;
			distance = current;
		}
	}
	if (!item || item.id != "box") { return "{\"ok\":true,\"ready\":false}"; }
	var marker = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
	if (marker == null || marker.Id == 0) { return "{\"ok\":true,\"ready\":false}"; }
	var tr = item.transform;
	var id = marker.Id.ToString();
	if (mode == "framed") {
		var gap = UnityEngine.Mathf.Abs(UnityEngine.Camera.main.transform.position.x - body.transform.position.x);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = gap < 4f, gap, id });
	}
	if (mode == "free") {
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = !tr.parent && item.rb.simulated && item.rb.bodyType == UnityEngine.RigidbodyType2D.Dynamic, id, x = tr.position.x, y = tr.position.y });
	}
	if (mode == "pickup") {
		if (tr.parent || !body.DoPickupCheck(item, true)) { return "{\"ok\":true,\"ready\":false}"; }
		body.PickUpItem(item, slot);
	}
	if (mode == "swap") {
		var from = -1;
		for (var i = 0; i < body.slots.Length; i++) {
			if (body.GetItem(i) == item) { from = i; break; }
		}
		if (from < 0) { return "{\"ok\":false,\"error\":\"no-slot\"}"; }
		body.SwapSlots(from, slot);
	}
	if (body.GetItem(slot) != item) { return "{\"ok\":false,\"error\":\"wrong-slot\"}"; }
	if (mode == "drop") {
		body.DropItem(item);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = !tr.parent, ready = true, id });
	}
	var anchor = body.slots[slot].transform.position;
	if (mode == "late") {
		var control = (CasualtiesUnknownOnline.Runtime.Session.Items.IItemControl)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.IItemControl));
		control.FireItemMoveReceived(new[] { new CasualtiesUnknownOnline.Protocol.Wire.WireItemMoveEntry {
			ItemId = marker.Id, X = anchor.x + 4f, Y = anchor.y - 2f, Rotation = 37f, VelX = 2f, AngularVelocity = 14f
		} });
	}
	var sr = item.GetComponent<UnityEngine.SpriteRenderer>();
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = true, id, slot,
		offset = (tr.position - anchor).magnitude, center = (sr.bounds.center - anchor).magnitude, angle = tr.localEulerAngles.z,
		simulated = item.rb.simulated, drawn = sr.enabled && item.gameObject.activeInHierarchy });
}))()
