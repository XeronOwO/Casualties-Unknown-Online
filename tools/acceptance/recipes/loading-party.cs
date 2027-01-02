// recipe: loading-party
// args: none
// returns: ok, depth, visible, native, seats, characters, distinct, interactive, line, moving, active
// serves: two-member-loading-party
// Read the actual layer stack independently of the announced roster.
((System.Func<string>)(() => {
	var game = WorldGeneration.world;
	if (game == null || game.genRects == null || game.genRects.Length < 3 || game.genRects[2] == null) {
		return "{\"ok\":true,\"depth\":-1}";
	}
	var anchor = game.genRects[2];
	var portrait = anchor.GetComponent<UnityEngine.UI.Image>();
	var seats = 0;
	var characters = new System.Collections.Generic.List<int>();
	var interactive = false;
	var points = new System.Collections.Generic.HashSet<UnityEngine.Vector2>();
	foreach (UnityEngine.Transform child in anchor) {
		if (child.name != "CUO Loading Seat") { continue; }
		var image = child.GetComponent<UnityEngine.UI.Image>();
		if (image == null || !image.enabled || image.sprite == null) { continue; }
		seats++;
		characters.Add(System.Array.IndexOf(game.podImages, image.sprite) % (game.podImages.Length / 2));
		points.Add(image.rectTransform.anchoredPosition);
		interactive |= image.raycastTarget;
	}
	var visible = game.loadingObject.activeInHierarchy;
	var native = portrait.enabled && portrait.sprite != null;
	var line = game.loadingText != null && game.loadingText.isActiveAndEnabled && !string.IsNullOrWhiteSpace(game.loadingText.text);
	var moving = game.genRects[1].GetComponent<UnityEngine.UI.Image>().enabled;
	var active = game.generatingWorld;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, depth = game.biomeDepth, visible, native, seats, characters = string.Join(",", characters), distinct = points.Count, interactive, line, moving, active });
}))()
