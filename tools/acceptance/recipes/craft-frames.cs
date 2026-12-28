// recipe: craft-frames
// args: mode=s index=n
// Inspect the game's current row instances, not the old objects awaiting end-of-frame destruction.
// serves: craft-frames
// Host-only fresh world. Live row changes do not force a list refresh or save settings.
((System.Func<string>)(() => {
	var camera = PlayerCamera.main;
	if (!camera || !camera.body || !camera.craftingPanel) return "{\"ok\":false,\"error\":\"no-world\"}";
	var mode = {{s:mode}};
	int index = (int){{n:index}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var type = typeof(CasualtiesUnknownOnline.Runtime.CuoBootstrap).Assembly.GetType("CasualtiesUnknownOnline.Runtime.Configuration.RecipeColorPreference", true);
	var pref = services.GetService(type);
	var current = HarmonyLib.AccessTools.Property(type, "Current");
	var entry = HarmonyLib.AccessTools.Field(type, "_entry").GetValue(pref);
	var config = HarmonyLib.AccessTools.Property(entry.GetType(), "ConfigFile").GetValue(entry, null);
	var file = (string)HarmonyLib.AccessTools.Property(config.GetType(), "ConfigFilePath").GetValue(config, null);
	var root = System.Environment.GetEnvironmentVariable("CUO_CONFIG_ROOT");
	if (string.IsNullOrEmpty(root) || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-cuo-acceptance") < 0
		|| !string.Equals(System.IO.Path.GetFullPath(root), System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file)), System.StringComparison.OrdinalIgnoreCase))
		return "{\"ok\":false,\"error\":\"requires-isolated-profile\"}";
	var fresh = (bool)HarmonyLib.AccessTools.Property(entry.GetType(), "DefaultValue").GetValue(entry, null);
	if (mode == "reload") {
		HarmonyLib.AccessTools.Method(config.GetType(), "Reload").Invoke(config, null);
		Settings.LoadSettings();
	}
	if (mode == "on" || mode == "off") {
		current.SetValue(pref, mode == "on", null);
		// Deliberately leave the game in the opposite state, without touching its saved options.
		PlayerCamera.clearerRecipes = mode == "off";
	}
	var enabled = (bool)current.GetValue(pref, null);
	var body = camera.body;
	if (mode == "supply" || mode == "withdraw") {
		if (index < 0 || index > 1) return "{\"ok\":false,\"error\":\"invalid-test-slot\"}";
		if (mode == "supply") {
			if (body.HoldingItem(index)) return "{\"ok\":false,\"error\":\"occupied-test-slot\"}";
			var foliage = Utils.Create("foliage", body.transform.position, 0f).GetComponent<Item>();
			foliage.condition = 1f;
			body.PickUpItem(foliage, index, true);
			if (!body.HoldingItem(foliage)) return "{\"ok\":false,\"error\":\"pickup-failed\"}";
		} else {
			if (!body.HoldingItem(index) || body.GetItem(index).id != "foliage") return "{\"ok\":false,\"error\":\"no-foliage\"}";
			var material = body.GetItem(index);
			body.DropItem(index);
			material.transform.position = body.transform.position + Vector3.right * 20f;
			Physics2D.SyncTransforms();
		}
	}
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
	if ((mode == "open" && !camera.craftingPanel.activeSelf) || (mode == "close" && camera.craftingPanel.activeSelf))
		camera.OpenCraftScreen();
	if (mode == "refresh") camera.RefreshRecipeList();
	if (mode == "category") camera.SetRecipeCategory(index);
	var list = typeof(PlayerCamera).GetField("recipeObjects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
		.GetValue(camera) as System.Collections.Generic.List<GameObject>;
	var rowId = 0;
	var rowReady = false;
	var rowTint = "";
	var disabledHeld = false;
	var rowEnabled = false;
	var detail = "";
	var rowSkill = "";
	var rowOutput = "";
	var rowSprite = "";
	var expectedSprite = "";
	var iconMatches = false;
	var examples = new System.Collections.Generic.List<object>();
	var colors = new System.Collections.Generic.Dictionary<string,int>();
	var mismatch = 0;
	var pending = 0;
	var available = 0;
	if (camera.craftingPanel.activeSelf && list != null) {
		const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
		foreach (var row in list) {
			var tip = row.GetComponent<UITooltip>();
			var follower = row.GetComponent("RecipeAvailabilityFrame");
			if (!follower) { pending++; continue; }
			var recipe = (Recipe)follower.GetType().GetField("_recipe", fields).GetValue(follower);
			var selected = recipe.index == camera.selectedRecipe;
			var view = camera.recipeScrollRect.viewport;
			var bounds = UnityEngine.RectTransformUtility.CalculateRelativeRectTransformBounds(view, row.transform);
			if (recipe.index != index && !selected && (bounds.max.y <= view.rect.yMin || bounds.min.y >= view.rect.yMax)) continue;
			var frame = ColorUtility.ToHtmlStringRGB(row.GetComponent<UnityEngine.UI.Image>().color);
			var label = ColorUtility.ToHtmlStringRGB(row.transform.GetChild(0).GetComponent<UnityEngine.UI.Graphic>().color);
			if (!colors.ContainsKey(frame)) colors.Add(frame, 0);
			colors[frame]++;
			if (tip.tipName != recipe.simpleName || Recipes.recipes[recipe.index] != recipe) pending++;
			var ready = recipe.GetItemsForRecipe() != null;
			if (ready) available++;
			var wanted = enabled ? (ready ? new Color(0.5f,1,0.5f) : new Color(0.5f,0,0))
				: ready ? Color.white : new Color(0.3f,0.3f,0.3f);
			var correct = frame == label && frame == ColorUtility.ToHtmlStringRGB(wanted);
			if (!correct) mismatch++;
			if (recipe.index == index) {
				var button = row.GetComponent<UnityEngine.UI.Button>();
				var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);
				if (mode == "hover") button.OnPointerEnter(pointer);
				if (mode == "leave") button.OnPointerExit(pointer);
				if (mode == "disable") {
					var prior = camera.selectedRecipe;
					button.interactable = false;
					button.OnPointerClick(pointer);
					disabledHeld = !button.interactable && prior != index && camera.selectedRecipe == prior;
				}
				if (mode == "enable") button.interactable = true;
				if (mode == "press") button.OnPointerClick(pointer);
				rowEnabled = button.IsInteractable();
				rowId = row.GetInstanceID();
				rowReady = ready;
				rowTint = frame;
				rowSkill = ColorUtility.ToHtmlStringRGB(row.transform.GetChild(1).GetComponent<UnityEngine.UI.Graphic>().color);
				var outputImage = row.transform.GetChild(2).GetComponent<UnityEngine.UI.Image>();
				rowOutput = outputImage ? ColorUtility.ToHtmlStringRGB(outputImage.color) : "";
				rowSprite = outputImage && outputImage.sprite ? outputImage.sprite.name : "";
				var expectedOutput = recipe.resultSprite.Item1;
				expectedSprite = expectedOutput ? expectedOutput.name : "";
				iconMatches = outputImage && outputImage.sprite == expectedOutput;
				detail = camera.craftingPanel.transform.GetChild(8).GetComponent<TMPro.TextMeshProUGUI>().text;
			}
			if (examples.Count < 4 || recipe.index == index)
				examples.Add(new { name=tip.tipName, recipe.index, ready, frame, label, correct });
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, mode, fresh, savedOrStaged=enabled,
		applied=(bool)HarmonyLib.AccessTools.Method(HarmonyLib.AccessTools.TypeByName("CasualtiesUnknownOnline.GameAdapter.PatchBridge"), "UseRecipeColors").Invoke(null, null), duplicate=Settings.GetAllSettings().Any(s => s.name == "clearerrecipes"),
		nativeValue=PlayerCamera.clearerRecipes, open=camera.craftingPanel.activeSelf,
		requestedIndex=index, selectedName, resultId, inputCount, firstInputs, wasMadeBefore, madeAfter, resultDelta,
		rows=list == null ? 0 : list.Count, colors, available, pending, mismatch, examples,
		current=camera.selectedRecipe, rowId, rowReady, rowTint, rowEnabled, disabledHeld, rowSkill, rowOutput,
		rowSprite, expectedSprite, iconMatches, detail });
}))()
