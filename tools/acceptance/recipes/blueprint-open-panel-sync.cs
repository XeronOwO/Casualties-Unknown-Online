// recipe: blueprint-open-panel-sync
// args: mode=s index=n
// serves: pinyin-crafting-search-freezes-and-crashes — verify a live blueprint unlock updates an already-open peer crafting list
// returns: ok, mode, index, recipeIntBefore, recipeIntAfter, visible, rowBound, panelOpen, localIntBefore, localIntAfter, skillTargetIndex, skillTargetVisible, error
//
// Run `prepare` on the guest to select a hidden high-Intelligence recipe and leave its crafting panel open. Run `use` on the
// host with that index. The host uses a real blueprint through Body.UseItem, which awards native Intelligence experience,
// reveals a separate skill-gated recipe, and sends the blueprint unlock through CUO's existing network path. Run `observe`
// on the guest to confirm the incoming unlock made its row appear without closing the panel. Use
// `repeat` on the original reader to read another copy after enabling sharing.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var mode = {{s:mode}};
	var requestedIndex = (int)({{n:index}});
	if (mode != "prepare" && mode != "use" && mode != "repeat" && mode != "observe") { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "invalid-mode" }); }
	var camera = PlayerCamera.main;
	if (!camera || camera.body == null || Recipes.recipes == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-live-crafting-state" }); }
	if (mode != "observe" && !camera.craftingPanel.activeSelf) { camera.OpenCraftScreen(); }
	if (mode != "observe" && !camera.craftingPanel.activeSelf) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "crafting-panel-did-not-open" }); }
	var cameraType = camera.GetType();
	var itemFilter = cameraType.GetField("recipeItemFilter", flags)?.GetValue(camera) as Item;
	if (mode != "observe" && (!string.IsNullOrEmpty(camera.recipeFilter) || itemFilter != null)) { camera.ClearRecipeFilter(); }
	var rowsField = cameraType.GetField("recipeObjects", flags);
	if (rowsField == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "native-row-list-unavailable" }); }
	if (mode == "prepare")
	{
		var targetIndex = requestedIndex;
		if (targetIndex < 0)
		{
			for (var index = 0; index < Recipes.recipes.Count; index++)
			{
				var candidate = Recipes.recipes[index];
				if (candidate != null && !candidate.specialKnown && candidate.INT > 0 && !candidate.visible) { targetIndex = candidate.index; break; }
			}
		}
		if (targetIndex < 0 || targetIndex >= Recipes.recipes.Count || Recipes.recipes[targetIndex] == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-hidden-high-level-recipe" }); }
		var target = Recipes.recipes[targetIndex];
		if (target.specialKnown || target.INT <= 0 || target.visible) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "target-is-not-hidden" }); }
		var rows = rowsField.GetValue(camera) as System.Collections.ICollection;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, mode, index = targetIndex, intelligence = camera.body.skills.INT, recipeIntBefore = target.INT, visible = target.visible, panelOpen = camera.craftingPanel.activeSelf, rows = rows == null ? 0 : rows.Count });
	}
	if (requestedIndex < 0 || requestedIndex >= Recipes.recipes.Count || Recipes.recipes[requestedIndex] == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "bad-recipe-index" }); }
	var recipe = Recipes.recipes[requestedIndex];
	if (mode == "use" || mode == "repeat")
	{
		if (mode == "repeat" && recipe.INT != 0) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "recipe-not-yet-known" }); }
		if (mode == "use" && recipe.INT == 0) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "recipe-already-unlocked" }); }
		var skills = camera.body.skills;
		var skillTarget = (Recipe)null;
		for (var index = 0; index < Recipes.recipes.Count; index++)
		{
			var candidate = Recipes.recipes[index];
			if (candidate == null || candidate.index == requestedIndex || candidate.specialKnown || candidate.INT < 4) { continue; }
			if (skillTarget == null || candidate.INT < skillTarget.INT) { skillTarget = candidate; }
		}
		if (skillTarget == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-separate-skill-gated-recipe" }); }
		var localBaseline = skillTarget.INT - 4;
		var experienceGain = 25f * Skills.xpGainMult;
		if (experienceGain <= 0f) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "intelligence-experience-disabled" }); }
		skills.INT = localBaseline;
		skills.UpdateExpBoundaries();
		skills.expINT = skills.maxINT - experienceGain * 0.5f;
		camera.RefreshRecipeList();
		if (skillTarget.visible) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "skill-target-visible-before-blueprint" }); }
		var go = Utils.Create("blueprint", camera.body.transform.position, 0f);
		if (!go) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "blueprint-factory-failed" }); }
		var item = go.GetComponent<Item>();
		var blueprint = go.GetComponent<BlueprintScript>();
		if (item == null || blueprint == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "blueprint-component-unavailable" }); }
		var slot = -1;
		for (var index = 0; index < camera.body.slots.Length; index++)
		{
			if (camera.body.slots[index] != null && camera.body.slots[index].canPickUp && !camera.body.HoldingItem(index)) { slot = index; break; }
		}
		if (slot < 0) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "no-free-pickup-slot" }); }
		blueprint.recipeIndex = requestedIndex;
		camera.body.PickUpItem(item, slot, true);
		if (!camera.body.HoldingItem(item)) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "blueprint-was-not-picked-up" }); }
		var intelligenceBefore = skills.INT;
		var recipeIntBefore = recipe.INT;
		camera.body.UseItem(item);
		var intelligenceAfter = skills.INT;
		var rowBound = false;
		var skillTargetRowBound = false;
		var frameType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame, CasualtiesUnknownOnline.GameAdapter", false);
		var rowList = rowsField.GetValue(camera) as System.Collections.IEnumerable;
		if (rowList != null)
		{
			foreach (UnityEngine.GameObject row in rowList)
			{
				if (!row) { continue; }
				var frame = frameType == null ? null : row.GetComponent(frameType);
				var recipeField = frame == null ? null : frameType.GetField("_recipe", flags);
				var boundRecipe = recipeField == null ? null : recipeField.GetValue(frame);
				if (System.Object.ReferenceEquals(boundRecipe, recipe)) { rowBound = true; }
				if (System.Object.ReferenceEquals(boundRecipe, skillTarget)) { skillTargetRowBound = true; }
			}
		}
		var skillTargetVisible = skillTarget.visible && skillTargetRowBound;
		var ok = recipe.INT == 0 && recipe.visible && rowBound && intelligenceAfter > intelligenceBefore && skillTargetVisible;
		return System.Text.Json.JsonSerializer.Serialize(new { ok, mode, index = requestedIndex, recipeIntBefore, recipeIntAfter = recipe.INT, visible = recipe.visible, rowBound, panelOpen = camera.craftingPanel.activeSelf, localIntBefore = intelligenceBefore, localIntAfter = intelligenceAfter, skillTargetIndex = skillTarget.index, skillTargetVisible });
	}
	if (!camera.craftingPanel.activeSelf) { return System.Text.Json.JsonSerializer.Serialize(new { ok = false, mode, index = requestedIndex, error = "panel-closed-before-remote-unlock-observation" }); }
	var targetRowBound = false;
	var matchCount = 0;
	var afterRows = rowsField.GetValue(camera) as System.Collections.IEnumerable;
	var finalFrameType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame, CasualtiesUnknownOnline.GameAdapter", false);
	if (afterRows != null)
	{
		foreach (UnityEngine.GameObject row in afterRows)
		{
			if (!row) { continue; }
			var frame = finalFrameType == null ? null : row.GetComponent(finalFrameType);
			var recipeField = frame == null ? null : finalFrameType.GetField("_recipe", flags);
			var boundRecipe = recipeField == null ? null : recipeField.GetValue(frame);
			if (System.Object.ReferenceEquals(boundRecipe, recipe)) { targetRowBound = true; matchCount++; }
		}
	}
	var observed = recipe.INT == 0 && recipe.visible && targetRowBound && matchCount == 1;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = observed, mode, index = requestedIndex, recipeIntBefore = -1, recipeIntAfter = recipe.INT, visible = recipe.visible, rowBound = targetRowBound, matchingRows = matchCount, panelOpen = camera.craftingPanel.activeSelf, localIntBefore = -1, localIntAfter = camera.body.skills.INT, skillTargetIndex = -1, skillTargetVisible = false });
}))()
