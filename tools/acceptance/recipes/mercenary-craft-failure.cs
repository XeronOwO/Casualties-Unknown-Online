// recipe: mercenary-craft-failure
// args: mode=s
// serves: ending
// returns: ok, mode, recipeInt, ingredientCount, spawned, materialsAvailable, crafterInt, roll, crafted, scarf, scarfCount, ready
//
// Stages the scarf recipe's ingredients as shared world items, inspects them from the local crafter,
// or runs Recipe.TryMake at INT 16 with a seeded native no-product roll.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null || WorldGeneration.world == null) { return "{\"ok\":false,\"error\":\"no-world-body\"}"; }
	Recipe recipe = null;
	for (var i = 0; i < Recipes.recipes.Count; i++) {
		var row = Recipes.recipes[i];
		if (row != null && row.result != null && row.result.id == "mercscarf") { recipe = row; break; }
	}
	if (recipe == null) { return "{\"ok\":false,\"error\":\"no-mercscarf-recipe\"}"; }
	if (mode == "stage") {
		var spawned = 0;
		var names = new System.Text.StringBuilder();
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
			if (spawned > 0) { names.Append(','); }
			names.Append(item.id);
			spawned++;
		}
		var available = recipe.GetItemsForRecipe() != null;
		return "{\"ok\":true,\"mode\":\"stage\",\"recipeInt\":" + recipe.INT
			+ ",\"ingredientCount\":" + recipe.items.Count + ",\"spawned\":" + spawned
			+ ",\"materialsAvailable\":" + (available ? "true" : "false")
			+ ",\"ingredients\":[\"" + names.ToString().Replace(",", "\",\"") + "\"]}";
	}
	if (mode == "inspect") {
		var materials = recipe.GetItemsForRecipe();
		return "{\"ok\":true,\"mode\":\"inspect\",\"recipeInt\":" + recipe.INT
			+ ",\"ingredientCount\":" + recipe.items.Count
			+ ",\"materialsAvailable\":" + (materials != null ? "true" : "false")
			+ ",\"ready\":" + (materials != null ? "true" : "false") + "}";
	}
	if (mode != "fail") { return "{\"ok\":false,\"error\":\"bad-mode\"}"; }
	if (recipe.GetItemsForRecipe() == null) { return "{\"ok\":false,\"error\":\"materials-unavailable\"}"; }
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
	return "{\"ok\":true,\"mode\":\"fail\",\"recipeInt\":" + recipe.INT + ",\"crafterInt\":16"
		+ ",\"seed\":" + seed + ",\"roll\":" + roll.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"crafted\":" + (crafted ? "true" : "false") + ",\"scarf\":" + (crafted ? "true" : "false")
		+ ",\"scarfCountBefore\":" + scarfCountBefore + ",\"scarfCountAfter\":" + scarfCountAfter + "}";
}))()
