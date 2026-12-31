// recipe: category-items
// args: mode=s id=s
// serves: world-commands
// Follow the same loose objects through pickup, drop, reconnect and Continue.
((System.Func<string>)(() => {
	var body = PlayerCamera.main ? PlayerCamera.main.body : null;
	if (!body) return "{\"ok\":false,\"error\":\"no-body\"}";
	var mode = {{s:mode}};
	var tracked = ulong.Parse({{s:id}});
	var domain = System.AppDomain.CurrentDomain;
	var key = "CUO.acceptance.category-flight." + tracked;
	if (mode == "watch")
	{
		var flight = new float[] {0, float.MinValue, 0, 0};
		domain.SetData(key,flight);
		System.Collections.IEnumerator Observe()
		{
			var until = Time.realtimeSinceStartup + 20f;
			while (domain.GetData(key) == flight && Time.realtimeSinceStartup < until)
			{
				Item copy;
				if (CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(tracked, out copy)
					&& copy && copy.rb && !copy.transform.parent && copy.rb.simulated)
				{
					flight[0]++;
					flight[1] = Mathf.Max(flight[1],copy.transform.position.x);
					flight[2] = Mathf.Max(flight[2],copy.rb.velocity.x);
					if (copy.rb.collisionDetectionMode != CollisionDetectionMode2D.Continuous) flight[3]++;
				}
				yield return null;
			}
		}
		body.StartCoroutine(Observe());
		return "{\"ok\":true}";
	}
	if (mode == "flight")
	{
		var flight = (float[])domain.GetData(key);
		domain.SetData(key,null);
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,frames=flight[0],furthest=flight[1],forward=flight[2],discrete=flight[3]});
	}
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
	if (mode == "pickup" || mode == "drop" || mode == "throw")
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
		else if (!body.HoldingItem(target)) return "{\"ok\":false,\"error\":\"not-held\"}";
		else if (mode == "drop") body.DropItem(target);
		else
		{
			var aim = body.targetLookPos;
			var hand = body.handSlot;
			try
			{
				for (var slot = 0; slot < body.slots.Length; slot++)
					if (body.GetItem(slot) == target) body.handSlot = slot;
				if (body.GetItem(body.handSlot) != target) return "{\"ok\":false,\"error\":\"wrong-hand\"}";
				body.targetLookPos = target.transform.position + new Vector3(7f,1.5f,0f);
				body.ThrowItem(1f);
				return System.Text.Json.JsonSerializer.Serialize(new {ok=true,held=body.HoldingItem(target),x=target.transform.position.x,
					forward=target.rb.velocity.x,continuous=target.rb.collisionDetectionMode==CollisionDetectionMode2D.Continuous});
			}
			finally
			{
				body.handSlot = hand;
				body.targetLookPos = aim;
			}
		}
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
