// recipe: crafting-browse
// args: query=s index=n
// returns: ok, filter, selected
//
// Leave an observer partway through the native filtered list before a remote unlock.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	var query = {{s:query}};
	var index = (int)({{n:index}});
	if (!camera || !camera.craftingPanel.activeSelf || Recipes.recipes == null || index < 0 || index >= Recipes.recipes.Count || !Recipes.recipes[index].visible)
	{
		return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "missing-craftable-list-selection" });
	}
	camera.recipeFilterField.text = query;
	camera.SelectRecipe(index);
	camera.recipeScrollRect.StopMovement();
	camera.recipeScrollRect.verticalNormalizedPosition = 0.5f;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = camera.recipeFilter == query && camera.selectedRecipe == index, filter = camera.recipeFilter, selected = camera.selectedRecipe });
}))()
