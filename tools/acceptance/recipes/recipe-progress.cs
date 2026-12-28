// recipe: recipe-progress
// args: indices=s
// returns: ok, panelOpen, intelligence, selected, filter, scroll, recipes
//
// Inspect several recipes without opening the panel, changing a filter or recalculating any rows.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (!camera || camera.body == null || Recipes.recipes == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-live-crafting-state" }); }
	var recipes = new System.Collections.Generic.List<object>();
	foreach (var key in ({{s:indices}}).Split('|'))
	{
		if (!int.TryParse(key, out var index) || index < 0 || index >= Recipes.recipes.Count || Recipes.recipes[index] == null)
		{
			return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "bad-recipe-index" });
		}
		var recipe = Recipes.recipes[index];
		recipes.Add(new { index, requirement = recipe.INT, recipe.hasMadeBefore, recipe.specialKnown, recipe.visible });
	}
	var scroll = camera.recipeScrollRect && camera.recipeScrollRect.content ? camera.recipeScrollRect.content.anchoredPosition.y : 0f;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, panelOpen = camera.craftingPanel.activeSelf, intelligence = camera.body.skills.INT, selected = camera.selectedRecipe, filter = camera.recipeFilter, scroll, recipes });
}))()
