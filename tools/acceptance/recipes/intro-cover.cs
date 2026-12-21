// recipe: intro-cover
// args: mode=s
// returns: ok, warning, lore, menu, picking, playEnabled, playX, playY, warningX, warningY
// Read the actual visibility of the native menu. Dismiss only the title lore
// for a manual fixture; entry checks use read and must pass without dismissal.
((System.Func<string>)(() => {
	var menu = PreRunScript.instance;
	var mode = {{s:mode}};
	if (mode == "dismiss" && ScrollableText.textExists && (!WorldGeneration.world || (WorldGeneration.world.biomeDepth == 0 && !WorldGeneration.world.cutsceneActive))) {
		ScrollableText.ForceClose();
	}
	var play = false;
	var center = Vector2.zero;
	foreach (var b in UnityEngine.Object.FindObjectsOfType<AdaptiveButton>()) {
		if (b.action == AdaptiveButton.MenuAction.Play && b.enabled) {
			play = true;
			var rect = b.GetComponent<RectTransform>();
			center = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
		}
	}
	var yes = new System.Func<bool, string>(value => value ? "true" : "false");
	return "{\"ok\":true,\"warning\":" + yes(menu && menu.contentWarning.activeInHierarchy)
		+ ",\"lore\":" + yes(ScrollableText.textExists) + ",\"menu\":" + yes(menu != null)
		+ ",\"picking\":" + yes(menu && menu.charImages[0].gameObject.activeInHierarchy)
		+ ",\"playX\":" + Mathf.RoundToInt(center.x) + ",\"playY\":" + Mathf.RoundToInt(center.y)
		+ ",\"warningX\":" + (Screen.width / 2) + ",\"warningY\":" + (Screen.height / 2)
		+ ",\"playEnabled\":" + yes(play) + "}";
}))()
