// recipe: recipe-index-map
// args: none
// Read-only: compare visible native rows with the Recipe.index expected by the row click handler.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (!camera || !camera.craftingPanel) return "{\"ok\":false,\"error\":\"no-camera\"}";
	var visible = Recipes.GetVisibleRecipes();
	var rows = new System.Collections.Generic.List<object>();
	var errors = 0;
	foreach (var row in typeof(PlayerCamera).GetField("recipeObjects", System.Reflection.BindingFlags.NonPublic |
		System.Reflection.BindingFlags.Instance).GetValue(camera) as System.Collections.Generic.List<GameObject>) {
		if (!row || !row.TryGetComponent<UITooltip>(out var tip)) continue;
		var matches = visible.Where(r => r.simpleName == tip.tipName).ToList();
		if (matches.Count != 1) { errors++; rows.Add(new { tip.tipName, matches=matches.Count }); continue; }
		var recipe = matches[0];
		var at = recipe.index >= 0 && recipe.index < Recipes.recipes.Count ? Recipes.recipes[recipe.index] : null;
		var clickName = at != null ? at.simpleName : "-";
		if (clickName != tip.tipName) errors++;
		rows.Add(new { row=tip.tipName, recipe.index, arrayIndex=Recipes.recipes.IndexOf(recipe), clickName, resolves=clickName==tip.tipName });
	}
	var chosen = camera.selectedRecipe >= 0 && camera.selectedRecipe < Recipes.recipes.Count ? Recipes.recipes[camera.selectedRecipe] : null;
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, rows=rows.Count, errors, selected=camera.selectedRecipe,
		selectedName=chosen != null ? chosen.fullName : "-", first=System.Linq.Enumerable.Take(rows, 12) });
}))()
