// recipe: support-drop
// args: mode=s x=n y=n condition=n
// serves: machine-continue
// returns: ok, ready, cells, standing, damaged, buildings, copies, id
// Keep native chunk listeners and the support block. Give one live building a single recognizable roll.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var cell = new UnityEngine.Vector2Int((int)({{n:x}}), (int)({{n:y}}));
	var condition = (float)({{n:condition}});
	var world = WorldGeneration.world;
	if (world == null || world.generatingWorld) return "{\"ok\":true,\"ready\":false}";
	var supports = new System.Collections.Generic.Dictionary<UnityEngine.Vector2Int, BuildingEntity>();
	foreach (var b in UnityEngine.Object.FindObjectsOfType<BuildingEntity>()) {
		if (b == null || !b.requireGround) continue;
		var pos = b.blockPlacedOn;
		supports[pos] = supports.ContainsKey(pos) ? null : b;
	}
	if (mode == "find") {
		var cells = new System.Collections.Generic.SortedSet<string>();
		foreach (var entry in supports) {
			var b = entry.Value;
			if (b == null || b.animal || b.indestructible || b.health < 0.5f || b.GetComponent<StalactiteDropper>() != null) continue;
			var block = world.GetBlock(entry.Key);
			if (block == 0 || world.GetBlockDamage(entry.Key) != null || world.GetBlockInfo(block).health < 2f || world.GetBlockInfo(block).health > 1000f) continue;
			cells.Add(entry.Key.x + "," + entry.Key.y + "," + b.id);
		}
		return "{\"ok\":true,\"ready\":true,\"cells\":[\"" + string.Join("\",\"", System.Linq.Enumerable.Take(cells, 48)) + "\"]}";
	}
	BuildingEntity target;
	supports.TryGetValue(cell, out target);
	if (mode == "arm") {
		if (target == null || world.GetBlock(cell) == 0) return "{\"ok\":false,\"error\":\"no-support\"}";
		target.itemsDropOnDestroy = new ItemDrop[0];
		target.guaranteedDropAmount = 0;
		target.alwaysDrop = new ItemDrop[] { new ItemDrop { id = "scrapmetal", conditionMin = condition, conditionMax = condition } };
	}
	var id = 0UL;
	var copies = 0;
	foreach (var item in Item.allItems) {
		if (item == null || item.id != "scrapmetal" || System.Math.Abs(item.condition - condition) > 0.00001f) continue;
		copies++;
		var marker = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (marker != null) id = marker.Id;
	}
	var damage = world.GetBlockDamage(cell);
	return "{\"ok\":true,\"ready\":true,\"standing\":" + (world.GetBlock(cell) == 0 ? "false" : "true")
		+ ",\"damaged\":" + (damage != null && damage.damage > 0f ? "true" : "false") + ",\"buildings\":" + (supports.ContainsKey(cell) ? 1 : 0)
		+ ",\"copies\":" + copies + ",\"id\":\"" + id + "\"}";
}))()
