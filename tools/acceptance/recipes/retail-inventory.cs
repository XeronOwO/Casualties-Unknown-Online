// recipe: retail-inventory
// args: mode=s ids=s
// serves: retail-inventory
// returns: ok, ids, rows, preview, condensed, example, language, chinese, tool, slot, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var ids = {{s:ids}};
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	System.Func<Item,string> key = i => {
		var marker = i == null ? null : i.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		return marker == null ? "0" : marker.Id.ToString();
	};
	System.Func<string,Item> create = name => {
		var item = Utils.Create(name, body.transform.position, 0f).GetComponent<Item>();
		item.condition = 1f;
		return item;
	};
	var recipe = Recipes.recipes.Find(r => r.result.id == "stonefruitopen");
	var tubes = Recipes.recipes.Find(r => r.result.id == "scraptube" && r.result.amount == 2 && r.items[0].specificId == "scrapcube");
	if (mode == "stage" || mode == "store") {
		for (var slot = 0; slot < 5; slot++) if (body.HoldingItem(slot)) return "{\"ok\":false,\"error\":\"occupied-slot\"}";
	}
	if (mode == "stage") {
		var bag = create("duffelbag");
		bag.colorSwatch = 3;
		body.PickUpItem(bag, 3, true);
		var fruit = create("stonefruitclosed");
		body.PickUpItem(fruit, 0, true);
		bag.container.LoadItem(fruit);
		var wrench = create("wrench");
		body.PickUpItem(wrench, 1, true);
		var canvas = create("canvas");
		body.PickUpItem(canvas, 2, true);
		var rope = create("rope");
		body.PickUpItem(rope, 4, true);
		ids = key(bag) + "," + key(fruit) + "," + key(wrench) + "," + key(canvas) + "," + key(rope);
		var selected = recipe.GetItemsForRecipe();
		var match = selected != null && selected[0] == fruit && selected[1] == wrench && fruit.transform.parent == bag.transform;
		if (!camera.craftingPanel.activeSelf) camera.OpenCraftScreen();
		camera.SelectRecipe(recipe.index);
		var panel = camera.craftingPanel.transform.GetChild(8);
		var preview = false;
		var colour = Item.ColorSwatches[bag.colorSwatch];
		colour.a = 0.5f;
		for (var i = 0; i < panel.childCount; i++) {
			var icon = panel.GetChild(i);
			if (!icon.gameObject.activeInHierarchy || icon.childCount == 0) continue;
			var bg = icon.GetComponent<UnityEngine.UI.Image>();
			var fg = icon.GetChild(0).GetComponent<UnityEngine.UI.Image>();
			if (bg != null && fg != null && bg.color == colour && fg.sprite == bag.GetComponent<UnityEngine.SpriteRenderer>().sprite) preview = true;
		}
		var repeated = Recipes.recipes.Find(r => r.result.id == "foliagebag");
		var pin = camera.IngredientTextForRecipe(repeated, null, true);
		var label = Locale.GetItem("canvas");
		var condensed = pin.Contains(label + " <color=#FF0000>(1/2)") && pin.IndexOf(label) == pin.LastIndexOf(label);
		var rip = Recipes.recipes.Find(r => r.items.Exists(i => !i.specific && i.quality != null && i.quality.id == "rippable"));
		var example = rip != null && camera.IngredientTextForRecipe(rip, null, false).Contains(Locale.GetOther("craftexample").Replace("<>", label));
		var original = Locale.currentLang;
		var name = Locale.currentLangName;
		var chinese = false;
		var zhPin = "";
		var zhBag = "";
		var cachedBag = bag.Stats.fullName;
		try {
			Locale.currentLang = Newtonsoft.Json.JsonConvert.DeserializeObject<Language>(System.IO.File.ReadAllText(UnityEngine.Application.dataPath + "/Lang/zh-CN.json"));
			Locale.currentLangName = "zh-CN";
			bag.Stats.fullName = Locale.GetItem(bag.id);
			zhBag = bag.fullName;
			zhPin = camera.IngredientTextForRecipe(repeated, null, true);
			var canvasName = Locale.GetItem("canvas");
			chinese = zhBag.Contains("帆布背包") && canvasName == "帆布" && zhPin.Contains(canvasName + " <color=#FF0000>(1/2)")
				&& zhPin.IndexOf(canvasName) == zhPin.LastIndexOf(canvasName)
				&& camera.IngredientTextForRecipe(rip, null, false).Contains(Locale.GetOther("craftexample").Replace("<>", canvasName));
		} finally { bag.Stats.fullName = cachedBag; Locale.currentLang = original; Locale.currentLangName = name; }
		return System.Text.Json.JsonSerializer.Serialize(new { ok = match, ids, preview, condensed, example, language = Locale.currentLangName, label, pin, chinese, zhBag, zhPin });
	}
	if (mode == "store") {
		var pouch = create("materialpouch");
		var belt = create("belt");
		body.AutoPickUpItem(pouch);
		body.AutoPickUpItem(belt);
		var material = create("scrapmetal");
		var excluded = create("12gauge");
		body.AutoPickUpItem(material);
		body.AutoPickUpItem(excluded);
		var torch = create("torch");
		body.AutoPickUpItem(torch);
		belt.container.LoadItem(torch);
		var worn = body.GetWearableBySlotID("thighback") == pouch && body.GetWearableBySlotID("belt") == belt;
		var sorted = material.transform.parent == pouch.transform && body.HoldingItem(excluded) && excluded.Stats.HasTag("bullet");
		var stored = torch.transform.parent == belt.transform;
		// Leave space for one of the two products without changing the pouch capacity.
		var unit = Item.GlobalItems["scraptube"].weight;
		var free = pouch.container.maxWeight - pouch.container.GetHoldingWeight();
		for (var n = 0; free >= 2f * unit && n < 32; n++) {
			var filler = create("scrapmetal");
			filler.condition = UnityEngine.Mathf.InverseLerp(0.1f, filler.Stats.weight, free - 1.5f * unit);
			body.AutoPickUpItem(filler);
			if (filler.transform.parent != pouch.transform) return "{\"ok\":false,\"error\":\"filler-rejected\"}";
			free = pouch.container.maxWeight - pouch.container.GetHoldingWeight();
		}
		var cube = create("scrapcube");
		var cutter = create("makeshiftdiggingtool");
		body.PickUpItem(cube, 4, true);
		body.PickUpItem(cutter, 1, true);
		var chosen = tubes.GetItemsForRecipe();
		var split = free >= unit && free < 2f * unit && chosen != null && chosen[0] == cube && chosen[1] == cutter;
		ids = key(pouch) + "," + key(material) + "," + key(excluded) + "," + key(belt) + "," + key(torch) + "," + key(cube) + "," + key(cutter);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = worn && sorted && stored && split, worn, sorted, stored, free, unit, split, ids });
	}
	var inventory = body.GetAllItemsThorough();
	if (mode == "split") {
		var parts = ids.Split(',');
		var chosen = tubes.GetItemsForRecipe();
		if (chosen == null || key(chosen[0]) != parts[5] || key(chosen[1]) != parts[6]) return "{\"ok\":false,\"error\":\"tube-match-changed\"}";
		var old = body.skills.INT;
		try { body.skills.INT = tubes.INT; tubes.TryMake(); } finally { body.skills.INT = old; }
		var products = body.GetAllItemsThorough().FindAll(i => i.id == "scraptube" && !inventory.Contains(i));
		var pouch = body.GetWearableBySlotID("thighback");
		var packed = products.Find(i => i.transform.parent == pouch.transform);
		var loose = products.Find(i => body.HoldingItem(i));
		var slot = -1;
		for (var n = 0; n < body.slots.Length; n++) if (loose != null && body.GetItem(n) == loose) slot = n;
		ids = key(packed) + "," + key(loose);
		return System.Text.Json.JsonSerializer.Serialize(new { ok = products.Count == 2 && packed != null && slot >= 0, ids, slot, tool = chosen[1].condition });
	}
	if (mode == "age") {
		var torch = inventory.Find(i => key(i) == ids.Split(',')[4]);
		if (torch == null) return "{\"ok\":false,\"error\":\"missing-torch\"}";
		var old = torch.decayMultiplier;
		var rate = torch.Stats.rotSpeed * WorldGeneration.globalDecayRate * UnityEngine.Time.deltaTime * 0.01f;
		if (rate <= 0f) return "{\"ok\":false,\"error\":\"decay-paused\"}";
		try { torch.decayMultiplier = 0.2f / rate; torch.HandleDecay(); } finally { torch.decayMultiplier = old; }
		return System.Text.Json.JsonSerializer.Serialize(new { ok = torch.condition > 0f && torch.condition <= 0.8f, torch = torch.condition });
	}
	if (mode == "make") {
		if (camera.craftingPanel.activeSelf) camera.OpenCraftScreen();
		var chosen = recipe.GetItemsForRecipe();
		if (chosen == null || key(chosen[0]) != ids.Split(',')[1] || key(chosen[1]) != ids.Split(',')[2]) return "{\"ok\":false,\"error\":\"match-changed\"}";
		var old = body.skills.INT;
		try { body.skills.INT = recipe.INT; recipe.TryMake(); } finally { body.skills.INT = old; }
		var product = body.GetAllItemsThorough().Find(i => i.id == "stonefruitopen");
		var aged = 0;
		foreach (var item in inventory) {
			if (item == null || (item.id != "rope" && item.id != "canvas")) continue;
			if (item.Stats.decayMinutes != 250f) return "{\"ok\":false,\"error\":\"decay-minutes\"}";
			var multiplier = item.decayMultiplier;
			var rate = item.Stats.rotSpeed * WorldGeneration.globalDecayRate * UnityEngine.Time.deltaTime * 0.01f;
			if (rate <= 0f) return "{\"ok\":false,\"error\":\"decay-paused\"}";
			try { item.decayMultiplier = (item.id == "canvas" ? 0.15f : 0.25f) / rate; item.HandleDecay(); }
			finally { item.decayMultiplier = multiplier; }
			aged++;
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = product != null && aged == 2, aged, product = key(product), tool = chosen[1].condition });
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var rows = new System.Collections.Generic.List<object>();
	foreach (var id in ids.Split(',')) {
		var row = kernel.FindItem(ulong.Parse(id));
		var live = inventory.Find(i => key(i) == id);
		var slot = -1;
		for (var n = 0; live != null && n < body.slots.Length; n++) if (body.GetItem(n) == live) slot = n;
		Container parent = null;
		if (live != null) live.TryGetParentContainer(out parent);
		rows.Add(new { id, type = row.HasValue ? row.Value.Identity.DefinitionId : "", kind = row.HasValue ? row.Value.Location.Kind.ToString() : "missing",
			owner = row.HasValue ? row.Value.Location.Owner.Value.ToString() : "", parent = row.HasValue ? row.Value.Location.ParentItemId.ToString() : "0",
			fill = row.HasValue ? row.Value.Data.Condition : 0f, swatch = row.HasValue ? row.Value.Data.ColorSwatch : 0,
			local = live != null, slot, recordedSlot = row.HasValue ? row.Value.Data.SlotIndex : -1, actual = live == null ? "" : live.id, amount = live == null ? 0f : live.condition,
			bag = parent == null ? "0" : key(parent.GetComponent<Item>()), colour = live == null ? 0 : live.colorSwatch });
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, rows });
}))()
