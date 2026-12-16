// recipe: craft-vessel
// args: mode=s ids=s source=s
// serves: crafting-vessel
// returns: ok, matched, ids, product, ready, local, amount, sourceSlot, sourceKind, bagSlot, owner, empty, productHeld, error
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var ids = {{s:ids}};
	var nested = {{s:source}} == "bag";
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var camera = PlayerCamera.main;
	var body = camera == null ? null : camera.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var recipe = Recipes.recipes.Find(r => r.result.id == "syringe" && r.items.Count == 4 && r.items[0].specificId == "canteen" && r.items[3].specificId == "biochem");
	if (recipe == null) return "{\"ok\":false,\"error\":\"missing-recipe\"}";
	System.Func<Item,string> key = item => item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>().Id.ToString();
	if (mode == "stage") {
		for (var slot = 0; slot < 5; slot++) if (body.HoldingItem(slot)) return "{\"ok\":false,\"error\":\"occupied-slot\"}";
		System.Func<string,int,Item> give = (name, slot) => {
			var item = Utils.Create(name, body.transform.position, 0f).GetComponent<Item>();
			item.condition = 1f;
			if (name == "canteen") {
				var contents = item.GetComponent<WaterContainerItem>();
				contents.DrainAll();
				if (slot == 0) contents.AddLiquid("biochem", 30f);
			}
			body.PickUpItem(item, slot, true);
			return item;
		};
		var filled = give("canteen", 0);
		give("plasticchunk", 1);
		give("scraptube", 2);
		var line = recipe.items[0];
		var only = recipe.GetItemsForRecipeThorough();
		var pin = camera.IngredientTextForRecipe(recipe, null, true);
		var normal = camera.IngredientTextForRecipe(recipe, null, false);
		var marker = "<sprite index=24>" + Locale.GetItem("canteen");
		var absent = only[0] == null && only[3] == filled && !line.DoesUseItemType(filled) && recipe.GetItemsForRecipe() == null;
		var hints = normal.Contains(marker) && pin.Contains(marker + " <color=#FF0000>(0/1)") && pin.Contains(Locale.GetOther("biochem") + " <color=#00FF00>(1/1)");
		var tool = new RecipeItem(0f) { specific = true, specificId = "canteen", destroyItem = false };
		var items = new System.Collections.Generic.List<Item> { filled };
		var excluded = new System.Collections.Generic.List<Item>();
		var reusable = tool.GetMatchingItem(items, excluded) == filled;
		var water = filled.GetComponent<WaterContainerItem>();
		water.DrainAll();
		var drained = line.GetMatchingItem(items, excluded) == filled;
		water.AddLiquid("biochem", 30f);
		var refilled = line.GetMatchingItem(items, excluded) == null;
		var bag = give("duffelbag", 3);
		var spare = give("canteen", 4);
		var packed = nested ? filled : spare;
		if (!bag.container.CanHoldItem(packed)) return "{\"ok\":false,\"error\":\"cannot-load\"}";
		bag.container.LoadItem(packed);
		var both = recipe.GetItemsForRecipe();
		var mixed = both != null && both[0] == spare && both[3] == filled && packed.transform.parent == bag.transform;
		items.Insert(0, spare);
		var reversed = line.GetMatchingItem(items, excluded) == spare && excluded.Count == 0;
		ids = key(filled) + "," + key(spare) + "," + key(bag) + "," + session.LocalSteamId;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ids, absent, hints, reusable, drained, refilled, mixed, reversed,
			matched = absent && hints && reusable && drained && refilled && mixed && reversed });
	}
	var parts = ids.Split(',');
	if (mode == "make") {
		var chosen = recipe.GetItemsForRecipe();
		if (chosen == null || key(chosen[0]) != parts[1] || key(chosen[3]) != parts[0]) return "{\"ok\":false,\"error\":\"selection-changed\"}";
		var old = body.skills.INT;
		try { body.skills.INT = recipe.INT; recipe.TryMake(); } finally { body.skills.INT = old; }
		var syringe = body.GetAllItemsThorough().Find(i => i.id == "syringe");
		return System.Text.Json.JsonSerializer.Serialize(new { ok = syringe != null, product = syringe == null ? "" : key(syringe) });
	}
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var owner = ulong.Parse(parts[3]);
	var bagId = ulong.Parse(parts[2]);
	var source = kernel.FindItem(ulong.Parse(parts[0]));
	var second = kernel.FindItem(ulong.Parse(parts[1]));
	var bagRow = kernel.FindItem(bagId);
	var amount = 0f;
	if (source.HasValue) foreach (var liquid in source.Value.Data.Liquids) if (liquid.LiquidId == "biochem") amount += liquid.Amount;
	var empty = second.HasValue ? second.Value.Location.Kind.ToString() : "missing";
	var after = mode == "after";
	var expected = after ? 20f : 30f;
	var output = after ? kernel.FindItem(ulong.Parse(parts[4])) : null;
	var productHeld = output.HasValue && output.Value.Identity.DefinitionId == "syringe" && output.Value.Location.Kind.ToString() == "Carried" && output.Value.Location.Owner.Value == owner;
	var sourceSlot = source.HasValue ? source.Value.Data.SlotIndex : -1;
	var sourceKind = source.HasValue ? source.Value.Location.Kind.ToString() : "missing";
	var bagSlot = bagRow.HasValue ? bagRow.Value.Data.SlotIndex : -1;
	var sourcePlaced = source.HasValue && (nested ? sourceKind == "Contained" && source.Value.Location.ParentItemId == bagId
		: sourceKind == "Carried" && source.Value.Location.Owner.Value == owner && sourceSlot == 0);
	var sparePlaced = second.HasValue && (nested ? empty == "Carried" && second.Value.Location.Owner.Value == owner && second.Value.Data.SlotIndex == 4
		: empty == "Contained" && second.Value.Location.ParentItemId == bagId);
	var ready = sourcePlaced && System.Math.Abs(amount - expected) < 0.01f && bagSlot == 3 && bagRow.HasValue
		&& bagRow.Value.Location.Kind.ToString() == "Carried" && bagRow.Value.Location.Owner.Value == owner
		&& (after ? empty == "Terminal" && productHeld : sparePlaced);
	var inventory = body.GetAllItemsThorough();
	var vessel = inventory.Find(i => i.id == "canteen" && key(i) == parts[0]);
	var pack = body.GetItem(3);
	var local = session.LocalSteamId == owner && pack != null && key(pack) == parts[2] && vessel != null
		&& (nested ? vessel.transform.parent == pack.transform : body.GetItem(0) == vessel)
		&& System.Math.Abs(vessel.GetComponent<WaterContainerItem>().AmountOf("biochem") - expected) < 0.01f
		&& inventory.Exists(i => i.id == "canteen" && key(i) == parts[1]) != after && (!after || inventory.Exists(i => i.id == "syringe" && key(i) == parts[4]));
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready, local, amount, sourceSlot, sourceKind, bagSlot, owner, empty, productHeld });
}))()
