// recipe: online-rule-hover
// args: label=s focus=n
// serves: spectator-options
// returns: ok, found, x, y, frame, fits, visible, shown, onScreen, blocking
((System.Func<string>)(() => {
	var key = {{s:label}};
	var focus = {{n:focus}} != 0;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var panel = GameObject.Find("CUO Online UI Window");
	var scroll = panel != null ? panel.transform.Find("Scroll")?.GetComponent<UnityEngine.UI.ScrollRect>() : null;
	if (scroll == null || scroll.content == null) return "{\"ok\":true,\"found\":false}";
	var label = locale.T(key);
	foreach (var caption in scroll.content.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
		if (caption.text != label) continue;
		var area = scroll.viewport;
		var rect = caption.rectTransform;
		var center = rect.TransformPoint(rect.rect.center);
		if (focus) {
			var pos = scroll.content.anchoredPosition;
			var delta = area.rect.center.y - area.InverseTransformPoint(center).y;
			scroll.StopMovement();
			scroll.content.anchoredPosition = new Vector2(pos.x, Mathf.Clamp(pos.y + delta, 0f, Mathf.Max(0f, scroll.content.rect.height - area.rect.height)));
		}
		var hint = GameObject.Find("CUO Hover Text");
		var text = hint != null ? hint.GetComponentInChildren<TMPro.TextMeshProUGUI>() : null;
		var bounds = new Vector3[4];
		if (hint != null) ((RectTransform)hint.transform).GetWorldCorners(bounds);
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, found = true, frame = Time.frameCount, x = center.x, y = center.y,
			fits = !caption.isTextOverflowing, visible = area.rect.Contains(area.InverseTransformPoint(center)),
			shown = text != null ? text.text : "",
			onScreen = text != null && !text.isTextOverflowing && bounds[0].x >= 0f && bounds[0].y >= 0f && bounds[2].x <= Screen.width && bounds[2].y <= Screen.height,
			blocking = hint != null && (text.raycastTarget || hint.GetComponent<UnityEngine.UI.Image>().raycastTarget)
		});
	}
	return "{\"ok\":true,\"found\":false}";
}))()
