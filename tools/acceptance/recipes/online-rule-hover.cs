// recipe: online-rule-hover
// args: label=s focus=n
// serves: spectator-options, mod-join-rule, contextual-help
// returns: ok, found, x, y, frame, fits, visible, shown, matches, onScreen, opaque, blocking, selected, away, scrollY, edge
((System.Func<string>)(() => {
	var key = {{s:label}};
	var focus = (int){{n:focus}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var locale = (CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Localization.ILocalizationService));
	var panel = GameObject.Find("CUO Online UI Window");
	var scroll = panel != null ? panel.transform.Find("Scroll")?.GetComponent<UnityEngine.UI.ScrollRect>() : null;
	var hint = GameObject.Find("CUO Hover Text");
	var text = hint != null ? hint.GetComponentInChildren<TMPro.TextMeshProUGUI>() : null;
	var shown = text != null ? text.text : "";
	if (scroll == null || scroll.content == null) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found = false, shown });
	var label = locale.T(key);
	foreach (var caption in scroll.content.GetComponentsInChildren<TMPro.TextMeshProUGUI>()) {
		if (caption.text != label) continue;
		var area = scroll.viewport;
		var rect = caption.rectTransform;
		var center = rect.TransformPoint(rect.rect.center);
		if (focus != 0) {
			var pos = scroll.content.anchoredPosition;
			var target = focus == 2 ? area.rect.yMin + 25f : focus == 3 ? area.rect.yMax - 25f : area.rect.center.y;
			var delta = target - area.InverseTransformPoint(center).y;
			scroll.StopMovement();
			scroll.content.anchoredPosition = new Vector2(pos.x, Mathf.Clamp(pos.y + delta, 0f, Mathf.Max(0f, scroll.content.rect.height - area.rect.height)));
		}
		var selectedObject = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
		var expected = "";
		if (key == "admin.rule_allow_member_cheat_verbs") expected = locale.T("admin.cheat.switch_help");
		if (key == "admin.rule_energy_recovery_rate") expected = locale.T("admin.recovery_help");
		if (key == "admin.rule_sleep_acceleration") expected = locale.T("admin.sleep_acceleration_help");
		if (key == "admin.rule_native_binding_parity") expected = locale.T("admin.parity_help");
		if (key == "admin.template_review") expected = locale.T("admin.review_help");
		if (key.StartsWith("admin.cheat.")) expected = locale.T(key + "_help") + " " + locale.T("admin.cheat.direct_help");
		var point = area.InverseTransformPoint(center);
		var edge = Mathf.Min(point.y - area.rect.yMin, area.rect.yMax - point.y);
		var bounds = new Vector3[4];
		if (hint != null) ((RectTransform)hint.transform).GetWorldCorners(bounds);
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, found = true, frame = Time.frameCount, x = center.x, y = center.y,
			fits = !caption.isTextOverflowing, visible = area.rect.Contains(area.InverseTransformPoint(center)),
			shown, matches = shown != "" && shown == expected, edge, scrollY = scroll.content.anchoredPosition.y,
			selected = selectedObject ? selectedObject.GetInstanceID() : 0,
			away = hint != null && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)hint.transform, Input.mousePosition),
			onScreen = text != null && !text.isTextOverflowing && bounds[0].x >= 0f && bounds[0].y >= 0f && bounds[2].x <= Screen.width && bounds[2].y <= Screen.height,
			opaque = hint != null && hint.GetComponent<UnityEngine.UI.Image>().color.a == 1f,
			blocking = hint != null && (text.raycastTarget || hint.GetComponent<UnityEngine.UI.Image>().raycastTarget)
		});
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found = false, shown });
}))()
