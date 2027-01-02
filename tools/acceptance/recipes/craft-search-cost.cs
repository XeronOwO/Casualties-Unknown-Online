// recipe: craft-search-cost
// args: query=s
// serves: session-responsiveness
// returns: ok, cold, entries, tableMs, visible, literal, extended, literalMs, extendedMs
// Measure dictionary initialization separately from matching the current visible names.
// No field edit, recipe planning, material search, row creation or selection runs here.
((System.Func<string>)(() => {
	var query = {{s:query}};
	if (!PlayerCamera.main || !PlayerCamera.main.body || string.IsNullOrEmpty(query)) return "{\"ok\":false}";
	var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
	var dictionary = System.Type.GetType("CasualtiesUnknownOnline.PinyinSearch.Core.Search.PinyinDictionary, CasualtiesUnknownOnline.PinyinSearch.Core", false);
	var matcher = System.Type.GetType("CasualtiesUnknownOnline.PinyinSearch.Core.Search.NameSearchMatcher, CasualtiesUnknownOnline.PinyinSearch.Core", false);
	var names = new System.Collections.Generic.List<string>();
	foreach (var recipe in Recipes.GetVisibleRecipes(null)) names.Add(recipe.simpleName);
	var cold = dictionary != null && !(bool)dictionary.GetProperty("IsLoaded", flags).GetValue(null, null);
	var watch = System.Diagnostics.Stopwatch.StartNew();
	var entries = dictionary == null ? 0 : (int)dictionary.GetProperty("Count", flags).GetValue(null, null);
	var tableMs = watch.Elapsed.TotalMilliseconds;
	var literal = 0;
	var extended = 0;
	watch.Restart();
	foreach (var name in names) if (name.IndexOf(query, System.StringComparison.OrdinalIgnoreCase) >= 0) literal++;
	var literalMs = watch.Elapsed.TotalMilliseconds;
	var match = matcher == null ? null : (System.Func<string, string, bool>)matcher.GetMethod("Matches", flags).CreateDelegate(typeof(System.Func<string, string, bool>));
	watch.Restart();
	if (match != null) foreach (var name in names) if (match(name, query)) extended++;
	var extendedMs = watch.Elapsed.TotalMilliseconds;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, cold, entries, tableMs, visible = names.Count, literal, extended, literalMs, extendedMs });
}))()
