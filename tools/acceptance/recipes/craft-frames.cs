// recipe: craft-frames
// args: mode=s index=n
// Inspect the game's current row instances, not the old objects awaiting end-of-frame destruction.
// Modes: open, close, on, off, read, refresh, category, select, craft. Never writes settings.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (!camera || !camera.body || !camera.craftingPanel) return "{\"ok\":false,\"error\":\"no-world\"}";
	var mode = {{s:mode}};
	int index = (int){{n:index}};
	var setting = Settings.Get<SettingBool>("clearerrecipes");
	var fresh = (SettingBool)Settings.DefaultSettings().Find(s => s.name == "clearerrecipes");
	string resultId = "-", selectedName = "-", firstInputs = "";
	int priorResultCount = -1, inputCount = 0, resultDelta = 0;
	bool? wasMadeBefore = null, madeAfter = null;
	if (mode == "select" || mode == "craft") {
		camera.SelectRecipe(index);
		var recipe = index >= 0 && index < Recipes.recipes.Count ? Recipes.recipes[index] : null;
		if (recipe != null) {
			var inputItems = recipe.GetItemsForRecipe();
			resultId = recipe.result.id;
			inputCount = inputItems == null ? 0 : inputItems.Count;
			wasMadeBefore = recipe.hasMadeBefore;
			priorResultCount = camera.body.GetAllItemsThorough().Count(item => item.id == resultId);
			firstInputs = inputItems == null ? "" : string.Join(",", inputItems.Select(item => item.id).Take(6));
		}
		selectedName = camera.craftingPanel.transform.GetChild(5).GetComponent<TMPro.TextMeshProUGUI>().text;
		if (mode == "craft" && recipe != null) {
			camera.TryCraft();
			madeAfter = recipe.hasMadeBefore;
			resultDelta = camera.body.GetAllItemsThorough().Count(item => item.id == resultId) - priorResultCount;
			selectedName = camera.craftingPanel.transform.GetChild(5).GetComponent<TMPro.TextMeshProUGUI>().text;
		}
	}
	if (mode == "on" || mode == "off") {
		setting.SetValue(mode == "on");
		setting.Apply();
		if (camera.craftingPanel.activeSelf) camera.RefreshRecipeList();
	}
	if ((mode == "open" && !camera.craftingPanel.activeSelf) || (mode == "close" && camera.craftingPanel.activeSelf))
		camera.OpenCraftScreen();
	if (mode == "refresh") camera.RefreshRecipeList();
	if (mode == "category") camera.SetRecipeCategory(index);
	var list = typeof(PlayerCamera).GetField("recipeObjects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
		.GetValue(camera) as System.Collections.Generic.List<GameObject>;
	var examples = new System.Collections.Generic.List<object>();
	var colors = new System.Collections.Generic.Dictionary<string,int>();
	var mismatch = 0;
	var pending = 0;
	var available = 0;
	if (camera.craftingPanel.activeSelf && list != null) {
		var recipes = Recipes.GetVisibleRecipes().ToLookup(r => r.simpleName);
		foreach (var row in list) {
			var tip = row.GetComponent<UITooltip>();
			var matching = recipes[tip.tipName].ToList();
			var frame = ColorUtility.ToHtmlStringRGB(row.GetComponent<UnityEngine.UI.Image>().color);
			var label = ColorUtility.ToHtmlStringRGB(row.transform.GetChild(0).GetComponent<UnityEngine.UI.Graphic>().color);
			if (!colors.ContainsKey(frame)) colors.Add(frame, 0);
			colors[frame]++;
			if (matching.Count != 1) { pending++; continue; }
			var recipe = matching[0];
			var ready = recipe.GetItemsForRecipe() != null;
			if (ready) available++;
			var wanted = PlayerCamera.clearerRecipes ? (ready ? new Color(0.5f,1,0.5f) : new Color(0.5f,0,0))
				: ready ? Color.white : new Color(0.3f,0.3f,0.3f);
			var correct = frame == label && frame == ColorUtility.ToHtmlStringRGB(wanted);
			if (!correct) mismatch++;
			if (examples.Count < 4 || recipe.index == index)
				examples.Add(new { name=tip.tipName, recipe.index, ready, frame, label, correct });
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, mode, fresh=fresh.value, savedOrStaged=setting.value,
		applied=PlayerCamera.clearerRecipes, open=camera.craftingPanel.activeSelf,
		requestedIndex=index, selectedName, resultId, inputCount, firstInputs, wasMadeBefore, madeAfter, resultDelta,
		rows=list == null ? 0 : list.Count, colors, available, pending, mismatch, examples });
}))()
