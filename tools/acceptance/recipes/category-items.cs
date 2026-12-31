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
		var flight = new System.Collections.Generic.Dictionary<string,float> {
			{"steps",0}, {"furthest",-10000}, {"forward",0}, {"discrete",0}, {"wallX",-10000}, {"wallY",0}
		};
		domain.SetData(key,flight);
		System.Collections.IEnumerator Observe()
		{
			var until = Time.realtimeSinceStartup + 20f;
			var tick = new WaitForFixedUpdate();
			var contacts = new ContactPoint2D[12];
			var ground = LayerMask.NameToLayer("Ground");
			while (domain.GetData(key) == flight && Time.realtimeSinceStartup < until)
			{
				yield return tick;
				Item copy;
				if (CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(tracked, out copy)
					&& copy && copy.rb && !copy.transform.parent && copy.rb.simulated)
				{
					flight["steps"]++;
					flight["furthest"] = Mathf.Max(flight["furthest"],copy.rb.position.x);
					flight["forward"] = Mathf.Max(flight["forward"],copy.rb.velocity.x);
					if (copy.rb.collisionDetectionMode != CollisionDetectionMode2D.Continuous) flight["discrete"]++;
					var count = copy.rb.GetContacts(contacts);
					for (var index=0; index<count; index++)
					{
						var hit = contacts[index];
						if (Mathf.Abs(hit.normal.x) < 0.9f || hit.point.x <= flight["wallX"]) continue;
						if (hit.collider.gameObject.layer != ground && hit.otherCollider.gameObject.layer != ground) continue;
						flight["wallX"] = hit.point.x;
						flight["wallY"] = hit.point.y;
					}
				}
			}
		}
		body.StartCoroutine(Observe());
		return "{\"ok\":true}";
	}
	if (mode == "flight")
	{
		var flight = (System.Collections.Generic.Dictionary<string,float>)domain.GetData(key);
		domain.SetData(key,null);
		return System.Text.Json.JsonSerializer.Serialize(new {ok=true,flight});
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
				body.targetLookPos = target.transform.position + new Vector3(7f,3f,0f);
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
