// recipe: mercenary-craft-failure
// args: mode=s ids=s
// serves: ending
// returns: ok, mode, recipeInt, ingredientCount, spawned, materialsAvailable, crafterInt, roll, scarf, scarfCountBefore, scarfCountAfter, ready, ids, remaining, terminal, scarves
//
// Stages the scarf recipe's ingredients as shared world items, inspects them from the local crafter,
// or runs Recipe.TryMake at INT 16 with a seeded native no-product roll.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var expected = {{s:ids}};
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null || WorldGeneration.world == null) { return "{\"ok\":false,\"error\":\"no-world-body\"}"; }
	Recipe recipe = null;
	for (var i = 0; i < Recipes.recipes.Count; i++) {
		var row = Recipes.recipes[i];
		if (row != null && row.result != null && row.result.id == "mercscarf") { recipe = row; break; }
	}
	if (recipe == null) { return "{\"ok\":false,\"error\":\"no-mercscarf-recipe\"}"; }
	if (mode != "after" && (!recipe.specialKnown || recipe.INT != 18)) return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "recipe-locked", recipeInt = recipe.INT });
	if (mode == "stage") {
		var spawned = 0;
		var ingredients = new System.Collections.Generic.List<string>();
		for (var i = 0; i < recipe.items.Count; i++) {
			var ingredient = recipe.items[i];
			if (ingredient == null || !ingredient.specific || ingredient.isLiquid || string.IsNullOrEmpty(ingredient.specificId)) {
				return "{\"ok\":false,\"error\":\"unsupported-mercscarf-ingredient\"}";
			}
			var position = (UnityEngine.Vector2)body.transform.position + new UnityEngine.Vector2(0.75f + (i % 4) * 0.4f, 1.5f + (i / 4) * 0.35f);
			var gameObject = Utils.Create(ingredient.specificId, position, 0f);
			if (gameObject == null) { return "{\"ok\":false,\"error\":\"ingredient-create-failed\"}"; }
			var item = gameObject.GetComponent<Item>();
			if (item == null) { return "{\"ok\":false,\"error\":\"ingredient-item-missing\"}"; }
			item.condition = System.Math.Max(item.condition, ingredient.minimumCondition);
			ingredients.Add(item.id);
			spawned++;
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode, recipeInt = recipe.INT,
			ingredientCount = recipe.items.Count, spawned, ingredients, materialsAvailable = recipe.GetItemsForRecipe() != null });
	}
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var materials = recipe.GetItemsForRecipe();
	if (mode == "after") {
		var remaining = 0;
		var terminal = 0;
		var scarves = 0;
		foreach (var token in expected.Split(',')) {
			var id = ulong.Parse(token);
			Item scene;
			if (CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(id, out scene)) remaining++;
			var row = kernel.FindItem(id);
			if (row.HasValue && row.Value.Location.Kind == CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.Terminal) terminal++;
		}
		foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>(true)) if (item.id == "mercscarf") scarves++;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode, remaining, terminal, scarves, materialsAvailable = materials != null });
	}
	var matched = new System.Collections.Generic.List<string>();
	if (materials != null) foreach (var material in materials) {
		var instance = material.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (instance == null || instance.Id == 0 || material.transform.parent != null) continue;
		var row = kernel.FindItem(instance.Id);
		if (row.HasValue && row.Value.Location.Kind == CasualtiesUnknownOnline.GameState.Domains.Items.ItemLocationKind.World) matched.Add(instance.Id.ToString());
	}
	var ids = string.Join(",", matched);
	var ready = matched.Count == recipe.items.Count && (expected.Length == 0 || ids == expected);
	if (mode == "inspect" || !ready) {
		var details = new System.Collections.Generic.List<object>();
		if (!ready && expected.Length > 0) foreach (var token in expected.Split(',')) {
			var id = ulong.Parse(token);
			var row = kernel.FindItem(id);
			Item scene;
			var found = CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(id, out scene) && scene != null;
			details.Add(new { id = token, location = row.HasValue ? row.Value.Location.Kind.ToString() : "missing",
				name = found ? scene.id : "missing", condition = found ? scene.condition : -1f,
				distance = found ? UnityEngine.Vector2.Distance(body.transform.position, scene.transform.position) : -1f });
		}
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, mode, recipeInt = recipe.INT, ingredientCount = recipe.items.Count, materialsAvailable = materials != null, ready, ids, details });
	}
	if (mode != "fail") { return "{\"ok\":false,\"error\":\"bad-mode\"}"; }
	var oldInt = body.skills.INT;
	var oldExp = body.skills.expINT;
	var oldHappiness = body.happiness;
	var oldMadeBefore = recipe.hasMadeBefore;
	var oldRandom = UnityEngine.Random.state;
	var scarfCountBefore = 0;
	var scarfCountAfter = 0;
	var sceneItems = UnityEngine.Object.FindObjectsOfType<Item>();
	for (var i = 0; i < sceneItems.Length; i++) { if (sceneItems[i] != null && sceneItems[i].id == "mercscarf") { scarfCountBefore++; } }
	var seed = 0;
	var roll = 1f;
	var crafted = false;
	try {
		body.skills.INT = 16;
		recipe.hasMadeBefore = true;
		for (var candidate = 1; candidate <= 10000; candidate++) {
			UnityEngine.Random.InitState(candidate);
			var candidateRoll = UnityEngine.Random.value;
			if (candidateRoll < 0.5f) { seed = candidate; roll = candidateRoll; break; }
		}
		if (seed == 0) { return "{\"ok\":false,\"error\":\"failure-seed-not-found\"}"; }
		UnityEngine.Random.InitState(seed);
		recipe.TryMake();
		Item scarf;
		crafted = body.FindByIdThorough("mercscarf", out scarf);
		sceneItems = UnityEngine.Object.FindObjectsOfType<Item>();
		for (var i = 0; i < sceneItems.Length; i++) { if (sceneItems[i] != null && sceneItems[i].id == "mercscarf") { scarfCountAfter++; } }
	}
	finally {
		body.skills.INT = oldInt;
		body.skills.expINT = oldExp;
		body.skills.UpdateExpBoundaries();
		body.happiness = oldHappiness;
		recipe.hasMadeBefore = oldMadeBefore;
		UnityEngine.Random.state = oldRandom;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode, recipeInt = recipe.INT, crafterInt = 16,
		seed, roll, scarf = crafted, scarfCountBefore, scarfCountAfter });
}))()
