// recipe: shared-recipe-visibility
// args: mode=s index=n
// serves: shared-skill-gated-recipe-discovery — inspect a recipient's open list after another member's Intelligence discovery
// returns: ok, mode, index, localIntelligence, recipeIntelligence, nativeVisible, specialKnown, rowBound, matchingRows, panelOpen, error
//
// `observe` opens the native crafting panel, clears its current filter, and reads the row bound to the requested recipe.
// The caller supplies the index returned by the member that crossed the Intelligence boundary. The recipe remains above
// the observer's native visibility threshold, so a passing row proves shared visibility rather than a local skill change.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var mode = {{s:mode}};
	var requestedIndex = (int)({{n:index}});
	var camera = global::PlayerCamera.main;
	if (mode != "observe") { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, mode, error = "invalid-mode" }); }
	if (!camera || camera.body == null || global::Recipes.recipes == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, mode, error = "no-live-crafting-state" }); }
	if (requestedIndex < 0 || requestedIndex >= global::Recipes.recipes.Count || global::Recipes.recipes[requestedIndex] == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, mode, index = requestedIndex, error = "bad-recipe-index" }); }
	if (!camera.craftingPanel.activeSelf) { camera.OpenCraftScreen(); }
	if (!camera.craftingPanel.activeSelf) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, mode, index = requestedIndex, error = "crafting-panel-did-not-open" }); }
	var cameraType = camera.GetType();
	var itemFilter = cameraType.GetField("recipeItemFilter", flags)?.GetValue(camera) as global::Item;
	if (!string.IsNullOrEmpty(camera.recipeFilter) || itemFilter != null) { camera.ClearRecipeFilter(); }
	var rowsField = cameraType.GetField("recipeObjects", flags);
	if (rowsField == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, mode, index = requestedIndex, error = "native-row-list-unavailable" }); }
	var recipe = global::Recipes.recipes[requestedIndex];
	var rowBound = false;
	var matchingRows = 0;
	var frameType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame, CasualtiesUnknownOnline.GameAdapter", false);
	var rows = rowsField.GetValue(camera) as System.Collections.IEnumerable;
	if (rows != null)
	{
		foreach (UnityEngine.GameObject row in rows)
		{
			if (!row || frameType == null) { continue; }
			var frame = row.GetComponent(frameType);
			var recipeField = frame == null ? null : frameType.GetField("_recipe", flags);
			var boundRecipe = recipeField == null ? null : recipeField.GetValue(frame);
			if (!System.Object.ReferenceEquals(boundRecipe, recipe)) { continue; }
			matchingRows++;
			rowBound = true;
		}
	}
	var localIntelligence = camera.body.skills == null ? -1 : camera.body.skills.INT;
	var nativeThreshold = recipe.INT - 3;
	var nativeVisible = localIntelligence >= nativeThreshold;
	var observed = recipe.specialKnown && recipe.visible && rowBound && matchingRows == 1 && !nativeVisible;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = observed, mode, index = requestedIndex, localIntelligence, recipeIntelligence = recipe.INT, nativeVisible, specialKnown = recipe.specialKnown, rowBound, matchingRows, panelOpen = camera.craftingPanel.activeSelf, error = observed ? "" : "shared-visibility-not-observed" });
}))()
