// recipe: crafting-row-dynamic-refresh
// args: mode=s index=n intelligence=n
// serves: pinyin-crafting-search-freezes-and-crashes — verify pooled rows when native Intelligence visibility or a replicated blueprint unlock changes the result set
// returns: ok, mode, rowsBefore, rowsAfter, reusedRows, targetIndex, targetRowBound, visibleBefore, visibleAfter, intelligenceBefore, intelligenceAfter, craftRecipeIndex, error
//
// `skill` changes the local body's native Intelligence input. `craft-level-up` requires the staged syringe materials from
// craft-vessel, positions the first-craft Intelligence experience just below its next level, and calls PlayerCamera.TryCraft.
// The native Recipe.TryMake grants the experience and PlayerCamera.TryCraft refreshes the open list. `unlock` invokes the
// adapter's existing single-recipe receive path while the panel is open. The two-client blueprint path has its own fixture.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var mode = {{s:mode}};
	var requestedIndex = (int)({{n:index}});
	var requestedIntelligence = (int)({{n:intelligence}});
	if (mode != "skill" && mode != "unlock" && mode != "craft-level-up") { return "{\"ok\":false,\"error\":\"invalid-mode\"}"; }
	var camera = PlayerCamera.main;
	if (!camera || camera.body == null || Recipes.recipes == null) { return "{\"ok\":false,\"error\":\"no-live-crafting-state\"}"; }
	if (!camera.craftingPanel.activeSelf) { camera.OpenCraftScreen(); }
	if (!camera.craftingPanel.activeSelf) { return "{\"ok\":false,\"error\":\"crafting-panel-did-not-open\"}"; }
	var targetIndex = requestedIndex;
	var target = (Recipe)null;
	var craftRecipe = (Recipe)null;
	var cameraType = camera.GetType();
	var itemFilter = cameraType.GetField("recipeItemFilter", flags)?.GetValue(camera) as Item;
	if (!string.IsNullOrEmpty(camera.recipeFilter) || itemFilter != null) { camera.ClearRecipeFilter(); }
	var rowsField = cameraType.GetField("recipeObjects", flags);
	if (rowsField == null) { return "{\"ok\":false,\"error\":\"native-row-list-unavailable\"}"; }
	if (mode == "craft-level-up")
	{
		for (var index = 0; index < Recipes.recipes.Count; index++)
		{
			var candidate = Recipes.recipes[index];
			if (candidate != null && candidate.result != null && candidate.result.id == "syringe") { craftRecipe = candidate; break; }
		}
		if (craftRecipe == null) { return "{\"ok\":false,\"error\":\"syringe-recipe-unavailable\"}"; }
		if (craftRecipe.GetItemsForRecipe() == null) { return "{\"ok\":false,\"error\":\"staged-craft-materials-unavailable\"}"; }
		if (targetIndex < 0)
		{
			for (var index = 0; index < Recipes.recipes.Count; index++)
			{
				var candidate = Recipes.recipes[index];
				if (candidate == null || candidate.specialKnown || candidate.INT < craftRecipe.INT + 4) { continue; }
				if (target == null || candidate.INT < target.INT) { target = candidate; }
			}
			if (target != null) { targetIndex = target.index; }
		}
		else if (targetIndex >= 0 && targetIndex < Recipes.recipes.Count)
		{
			target = Recipes.recipes[targetIndex];
		}
		if (target == null || targetIndex < 0 || targetIndex >= Recipes.recipes.Count || target.specialKnown || target.INT < craftRecipe.INT + 4)
		{
			return "{\"ok\":false,\"error\":\"no-hidden-recipe-four-levels-above-staged-craft\"}";
		}
		var skills = camera.body.skills;
		var baselineIntelligence = target.INT - 4;
		if (baselineIntelligence < craftRecipe.INT) { return "{\"ok\":false,\"error\":\"craft-recipe-would-be-hidden-at-baseline\"}"; }
		var firstCraftExperience = 10f * Skills.xpGainMult;
		if (firstCraftExperience <= 0f) { return "{\"ok\":false,\"error\":\"intelligence-experience-disabled\"}"; }
		skills.INT = baselineIntelligence;
		skills.UpdateExpBoundaries();
		skills.expINT = skills.maxINT - firstCraftExperience * 0.5f;
		camera.RefreshRecipeList();
		if (target.visible) { return "{\"ok\":false,\"error\":\"target-visible-before-level-up\"}"; }
	}
	else
	{
		if (targetIndex < 0)
		{
			for (var index = 0; index < Recipes.recipes.Count; index++)
			{
				var candidate = Recipes.recipes[index];
				if (candidate != null && candidate.INT > 0 && !candidate.visible) { targetIndex = index; break; }
			}
		}
		if (targetIndex < 0 || targetIndex >= Recipes.recipes.Count || Recipes.recipes[targetIndex] == null) { return "{\"ok\":false,\"error\":\"no-hidden-recipe-candidate\"}"; }
		target = Recipes.recipes[targetIndex];
		if (target.visible) { return "{\"ok\":false,\"error\":\"target-already-visible\"}"; }
	}
	var visibleBefore = target.visible;
	var intelligenceBefore = camera.body.skills.INT;
	var beforeIds = new System.Collections.Generic.HashSet<int>();
	var rowsBefore = 0;
	var beforeList = rowsField.GetValue(camera) as System.Collections.IEnumerable;
	if (beforeList != null) { foreach (UnityEngine.GameObject row in beforeList) { if (row) { rowsBefore++; beforeIds.Add(row.GetInstanceID()); } } }
	var error = "";
	try
	{
		if (mode == "skill")
		{
			if (requestedIntelligence < camera.body.skills.INT || requestedIntelligence < 0) { return "{\"ok\":false,\"error\":\"intelligence-must-increase\"}"; }
			camera.body.skills.INT = requestedIntelligence;
			camera.body.skills.UpdateExpBoundaries();
			camera.RefreshRecipeList();
		}
		else if (mode == "unlock")
		{
			var bridgeType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge, CasualtiesUnknownOnline.GameAdapter", false);
			var bridge = bridgeType == null ? null : bridgeType.GetProperty("Impl", flags)?.GetValue(null, null);
			var domains = (object)null;
			if (bridge != null)
			{
				var bridgeFields = bridge.GetType().GetFields(flags);
				for (var fieldIndex = 0; fieldIndex < bridgeFields.Length; fieldIndex++)
				{
					if (bridgeFields[fieldIndex].FieldType.Name == "GameAdapterDomains") { domains = bridgeFields[fieldIndex].GetValue(bridge); break; }
				}
			}
			var apply = domains == null ? null : domains.GetType().GetField("RecipeUnlockApply", flags)?.GetValue(domains);
			var receive = apply == null ? null : apply.GetType().GetMethod("OnRecipeUnlockReceived", flags);
			if (receive == null) { return "{\"ok\":false,\"error\":\"recipe-unlock-apply-unavailable\"}"; }
			receive.Invoke(apply, new object[] { targetIndex });
		}
		else
		{
			if (craftRecipe.GetItemsForRecipe() == null) { return "{\"ok\":false,\"error\":\"craft-materials-lost-before-native-craft\"}"; }
			craftRecipe.hasMadeBefore = false;
			camera.selectedRecipe = craftRecipe.index;
			camera.TryCraft();
		}
	}
	catch (System.Exception exception)
	{
		var inner = exception.InnerException ?? exception;
		error = inner.GetType().Name;
	}
	var rowsAfter = 0;
	var reusedRows = 0;
	var targetRowBound = false;
	var frameType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame, CasualtiesUnknownOnline.GameAdapter", false);
	var afterList = rowsField.GetValue(camera) as System.Collections.IEnumerable;
	if (afterList != null)
	{
		foreach (UnityEngine.GameObject row in afterList)
		{
			if (!row) { continue; }
			rowsAfter++;
			if (beforeIds.Contains(row.GetInstanceID())) { reusedRows++; }
			var frame = frameType == null ? null : row.GetComponent(frameType);
			var recipeField = frame == null ? null : frameType.GetField("_recipe", flags);
			var boundRecipe = recipeField == null ? null : recipeField.GetValue(frame);
			var indexField = boundRecipe == null ? null : boundRecipe.GetType().GetField("index", flags);
			if (indexField != null && System.Convert.ToInt32(indexField.GetValue(boundRecipe), System.Globalization.CultureInfo.InvariantCulture) == targetIndex) { targetRowBound = true; }
		}
	}
	var visibleAfter = target.visible;
	var intelligenceAfter = camera.body.skills.INT;
	var ok = error.Length == 0 && visibleAfter && targetRowBound && (mode != "craft-level-up" || intelligenceAfter > intelligenceBefore && craftRecipe.hasMadeBefore);
	return "{\"ok\":" + (ok ? "true" : "false")
		+ ",\"mode\":\"" + mode + "\""
		+ ",\"rowsBefore\":" + rowsBefore.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"rowsAfter\":" + rowsAfter.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"reusedRows\":" + reusedRows.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"targetIndex\":" + targetIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"targetRowBound\":" + (targetRowBound ? "true" : "false")
		+ ",\"visibleBefore\":" + (visibleBefore ? "true" : "false")
		+ ",\"visibleAfter\":" + (visibleAfter ? "true" : "false")
		+ ",\"intelligenceBefore\":" + intelligenceBefore.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"intelligenceAfter\":" + intelligenceAfter.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"craftRecipeIndex\":" + (craftRecipe == null ? -1 : craftRecipe.index).ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"error\":\"" + error + "\"}";
}))()
