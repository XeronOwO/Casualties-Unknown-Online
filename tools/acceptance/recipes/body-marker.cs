// recipe: body-marker
// args: label=s swatch=n
// returns: ok, count, instanceId
// Reads the identity of a marked item directly from the local body's slots.
((System.Func<string>)(() => {
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-body\"}"; }
	var count = 0;
	var id = 0UL;
	for (var slot = 0; slot < body.slots.Length; slot++) {
		var item = body.GetItem(slot);
		if (item == null || item.label != {{s:label}} || item.colorSwatch != {{n:swatch}}) { continue; }
		count++;
		var stamp = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		id = stamp == null ? 0UL : stamp.Id;
	}
	return "{\"ok\":true,\"count\":" + count + ",\"instanceId\":\"" + id + "\"}";
}))()
