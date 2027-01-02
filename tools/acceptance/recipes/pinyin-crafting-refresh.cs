// recipe: pinyin-crafting-refresh
// args: query=s enabled=n
// Set enabled to 0 to measure the native path, including when the mod is absent.
// serves: pinyin-crafting-search-freezes-and-crashes — exercise one real crafting search-field change per game-thread eval
// returns: ok, fieldChanged, pinyinEnabled, filterApplied, rowsBefore, rows, reusedRows, clickedIndex, selectedIndex, comparisons, elapsedMs, queryLength, error
//
// Sets the native TMP_InputField.text property once so its registered onValueChanged listener runs PlayerCamera.UpdateRecipeFilter and the real RefreshRecipeList path. The requested text and Pinyin setting remain active until another eval changes them, avoiding a second unmeasured refresh. Restore the normal empty filter with a separate query='' enabled=1 eval.
((System.Func<string>)(() =>
{
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var query = {{s:query}};
	var requestedEnabled = (int)({{n:enabled}});
	if (query.Length > 64 || (requestedEnabled != 0 && requestedEnabled != 1)) { return "{\"ok\":false,\"error\":\"invalid-arguments\"}"; }
	var camera = PlayerCamera.main;
	if (!camera) { return "{\"ok\":false,\"error\":\"no-camera\"}"; }
	var cameraType = camera.GetType();
	var inputFieldInfo = cameraType.GetField("recipeFilterField", flags);
	var input = inputFieldInfo == null ? null : inputFieldInfo.GetValue(camera);
	var textProperty = input == null ? null : input.GetType().GetProperty("text", flags);
	var configType = System.Type.GetType("CasualtiesUnknownOnline.PinyinSearch.Core.PinyinSearchConfig, CasualtiesUnknownOnline.PinyinSearch.Core", false);
	var enabledField = configType == null ? null : configType.GetField("_enabled", flags);
	var configEntry = enabledField == null ? null : enabledField.GetValue(null);
	var valueProperty = configEntry == null ? null : configEntry.GetType().GetProperty("Value", flags);
	var scopeType = System.Type.GetType("CasualtiesUnknownOnline.PinyinSearch.Patches.RecipeSearchScope, CasualtiesUnknownOnline.PinyinSearch", false);
	var comparisonProperty = scopeType == null ? null : scopeType.GetProperty("ComparisonCount", flags);
	var activeQueryProperty = scopeType == null ? null : scopeType.GetProperty("Query", flags);
	var rowsField = cameraType.GetField("recipeObjects", flags);
	if (input == null || textProperty == null || rowsField == null) { return "{\"ok\":false,\"error\":\"native-search-field-unavailable\"}"; }
	if (valueProperty == null && (requestedEnabled != 0 || scopeType != null)) { return "{\"ok\":false,\"error\":\"pinyin-setting-unavailable\"}"; }
	var oldText = (string)textProperty.GetValue(input, null);
	if (string.Equals(oldText, query, System.StringComparison.Ordinal)) { return "{\"ok\":false,\"error\":\"unchanged-search-field\"}"; }
	var oldEnabled = valueProperty != null && (bool)valueProperty.GetValue(configEntry, null);
	var oldRowCount = 0;
	var ids = new System.Collections.Generic.HashSet<int>();
	var initialRows = rowsField.GetValue(camera) as System.Collections.IEnumerable;
	if (initialRows != null) { foreach (UnityEngine.GameObject row in initialRows) { if (row) { oldRowCount++; } } }
	var content = camera.recipeListContent;
	if (content) { for (var index = 0; index < content.childCount; index++) { var row = content.GetChild(index).gameObject; if (row && row.GetComponent<UnityEngine.UI.Button>()) { ids.Add(row.GetInstanceID()); } } }
	var comparisons = -1;
	var matches = 0;
	var reused = 0;
	var clickedIndex = -1;
	var selectedIndex = -1;
	var filterApplied = false;
	var activeQuery = false;
	var elapsed = 0.0;
	var error = "";
	var completed = false;
	try
	{
		if (valueProperty != null) { valueProperty.SetValue(configEntry, requestedEnabled == 1, null); }
		var timer = System.Diagnostics.Stopwatch.StartNew();
		textProperty.SetValue(input, query, null);
		timer.Stop();
		elapsed = timer.Elapsed.TotalMilliseconds;
		filterApplied = string.Equals((string)cameraType.GetField("recipeFilter", flags).GetValue(camera), query, System.StringComparison.Ordinal);
		var rowList = rowsField.GetValue(camera) as System.Collections.IEnumerable;
		if (rowList != null) { foreach (UnityEngine.GameObject row in rowList) { if (row) { matches++; if (ids.Contains(row.GetInstanceID())) { reused++; } } } }
		if (matches > 0 && rowList != null)
		{
			var frameType = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Items.RecipeAvailabilityFrame, CasualtiesUnknownOnline.GameAdapter", false);
			var selectedField = cameraType.GetField("selectedRecipe", flags);
			foreach (UnityEngine.GameObject row in rowList)
			{
				if (!row) { continue; }
				var button = row.GetComponent<UnityEngine.UI.Button>();
				var frame = frameType == null ? null : row.GetComponent(frameType);
				var recipeField = frame == null ? null : frameType.GetField("_recipe", flags);
				var boundRecipe = recipeField == null ? null : recipeField.GetValue(frame);
				var indexField = boundRecipe == null ? null : boundRecipe.GetType().GetField("index", flags);
				if (button == null || indexField == null) { continue; }
				clickedIndex = System.Convert.ToInt32(indexField.GetValue(boundRecipe), System.Globalization.CultureInfo.InvariantCulture);
				button.onClick.Invoke();
				selectedIndex = selectedField == null ? -1 : System.Convert.ToInt32(selectedField.GetValue(camera), System.Globalization.CultureInfo.InvariantCulture);
				if (selectedIndex != clickedIndex) { error = "reused-row-selected-a-different-recipe"; }
				break;
			}
			if (clickedIndex < 0) { error = "recipe-row-has-no-current-binding"; }
		}
		comparisons = comparisonProperty == null ? -1 : (int)comparisonProperty.GetValue(null, null);
		activeQuery = activeQueryProperty != null && activeQueryProperty.GetValue(null, null) != null;
		completed = true;
		if (!filterApplied) { error = "native-change-listener-did-not-apply-filter"; }
	}
	catch (System.Exception exception)
	{
		var inner = exception.InnerException ?? exception;
		error = inner.GetType().Name;
	}
	finally
	{
		if (!completed && valueProperty != null) { try { valueProperty.SetValue(configEntry, oldEnabled, null); } catch { } }
	}
	return "{\"ok\":" + (error.Length == 0 ? "true" : "false")
		+ ",\"fieldChanged\":true,\"pinyinEnabled\":" + (requestedEnabled == 1 ? "true" : "false")
		+ ",\"filterApplied\":" + (filterApplied ? "true" : "false")
		+ ",\"rowsBefore\":" + oldRowCount.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"rows\":" + matches.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"reusedRows\":" + reused.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"clickedIndex\":" + clickedIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"selectedIndex\":" + selectedIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"comparisons\":" + comparisons.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"scopeActive\":" + (activeQuery ? "true" : "false")
		+ ",\"elapsedMs\":" + elapsed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"queryLength\":" + query.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
		+ ",\"error\":\"" + error + "\"}";
}))()
