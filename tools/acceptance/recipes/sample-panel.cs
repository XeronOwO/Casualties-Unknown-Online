// recipe: sample-panel
// args: role=s host=s
// serves: sample-mod
// returns: ok, language, expected, matchingLabels, floatingWindows, spriteName, scale, point
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var ui = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Mods.IModUiControl)) as CasualtiesUnknownOnline.Runtime.Session.Mods.IModUiControl;
	var loc = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)) as CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService;
	var key = "cuo.example.session." + {{s:role}};
	var expected = loc.Format(key, {{s:host}});
	var floatingWindows = 0;
	foreach (var entry in ui.Windows) if (entry.ModId == "cuo.example") floatingWindows++;
	var matchingLabels = 0;
	foreach (var node in UnityEngine.Object.FindObjectsOfType<TMPro.TextMeshProUGUI>()) {
		if (!node.isActiveAndEnabled || node.text != expected) continue;
		for (var parent = node.transform.parent; parent != null; parent = parent.parent) {
			if (parent.name == "CUO Online UI Window") { matchingLabels++; break; }
		}
	}
	UnityEngine.Sprite sprite = null;
	foreach (var recipe in Recipes.recipes) {
		if (recipe.result.id == "example.dressing") { sprite = recipe.resultSprite.Item1; break; }
	}
	var spriteName = sprite == null ? "" : sprite.name;
	var scale = sprite == null ? 0f : sprite.pixelsPerUnit;
	var point = sprite != null && sprite.texture.filterMode == UnityEngine.FilterMode.Point;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = expected != key && matchingLabels == 1 && floatingWindows == 0
			&& spriteName == "kit.dressing.png" && scale == 16f && point,
		language = loc.Language, expected, matchingLabels, floatingWindows, spriteName, scale, point });
}))()
