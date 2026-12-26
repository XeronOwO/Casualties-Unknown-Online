// recipe: category-items
// args: mode=s id=s
// serves: world-commands
// Follow the same loose objects through pickup, drop, reconnect and Continue.
((System.Func<string>)(() => {
	var body = PlayerCamera.main ? PlayerCamera.main.body : null;
	if (!body) return "{\"ok\":false,\"error\":\"no-body\"}";
	var mode = {{s:mode}};
	var tracked = ulong.Parse({{s:id}});
	var category = "";
	var expected = int.MaxValue;
	foreach (var entry in ItemLootPool.pool)
	{
		if (entry.Value.Count < 2 || entry.Value.Count > expected || string.IsNullOrWhiteSpace(entry.Key) || entry.Key.Contains(" ")) continue;
		if (entry.Value.Contains("plushie")) continue;
		if (entry.Value.Count == expected && string.CompareOrdinal(entry.Key, category) >= 0) continue;
		category = entry.Key;
		expected = entry.Value.Count;
	}
	if (category == "") return "{\"ok\":false,\"error\":\"no-eligible-category\"}";
	if (mode == "pickup" || mode == "drop")
	{
		Item target;
		if (!CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(tracked, out target) || !target)
			return "{\"ok\":false,\"error\":\"missing-item\"}";
		if (mode == "pickup")
		{
			if (!body.DoPickupCheck(target, true)) return "{\"ok\":false,\"error\":\"out-of-reach\"}";
			for (var slot = 0; slot < body.slots.Length && !body.HoldingItem(target); slot++)
			{
				if (!body.HoldingItem(slot)) body.PickUpItem(target, slot);
			}
		}
		else if (body.HoldingItem(target)) body.DropItem(target);
		else return "{\"ok\":false,\"error\":\"not-held\"}";
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,held=body.HoldingItem(target),y=target.transform.position.y});
	}
	var rows = new System.Collections.Generic.List<object>();
	foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
	{
		if (item.transform.parent || (item.id != "plushie" && !ItemLootPool.pool[category].Contains(item.id))) continue;
		var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		var physics = item.GetComponent<UnityEngine.Rigidbody2D>();
		if (identity == null || identity.Id == 0 || physics == null) continue;
		rows.Add(new {id=identity.Id.ToString(),name=item.id,gravity=physics.gravityScale,px=item.transform.position.x,py=item.transform.position.y,
			speed=physics.velocity.magnitude,reachable=body.DoPickupCheck(item,true)});
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,category,expected,rows});
}))()
