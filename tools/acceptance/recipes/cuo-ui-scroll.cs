// recipe: cuo-ui-scroll
// args: x=n y=n delta=n
// serves: online-ui-ergonomics
// returns: source prefab, CUO dropdown typography, hit target and native scroll geometry. A zero delta only reads.
((System.Func<string>)(() => {
	var source = UnityEngine.Resources.Load<UnityEngine.GameObject>("Special/GameSettingDropdown");
	var native = source.GetComponentInChildren<TMPro.TMP_Dropdown>(true);
	var window = UnityEngine.GameObject.Find("CUO Online UI Window");
	var events = UnityEngine.EventSystems.EventSystem.current;
	if (window == null || events == null) { return "{\"ok\":false,\"error\":\"no-window-or-events\"}"; }
	var position = new UnityEngine.Vector2((float){{n:x}}, (float){{n:y}});
	var delta = (float){{n:delta}};
	var pointer = new UnityEngine.EventSystems.PointerEventData(events);
	pointer.position = position;
	pointer.scrollDelta = new UnityEngine.Vector2(0f, delta);
	var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
	events.RaycastAll(pointer, hits);
	var hit = hits.Count == 0 ? null : hits[0].gameObject;
	if (delta != 0f) {
		if (hit == null || !hit.transform.IsChildOf(window.transform)) { return "{\"ok\":false,\"error\":\"outside-cuo\"}"; }
		var receiver = UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hit, pointer, UnityEngine.EventSystems.ExecuteEvents.scrollHandler);
		if (receiver == null) { return "{\"ok\":false,\"error\":\"no-scroll-handler\"}"; }
	}
	var fields = new System.Collections.Generic.List<object>();
	foreach (var field in window.GetComponentsInChildren<TMPro.TMP_Dropdown>()) {
		fields.Add(new { value = field.captionText.text, expanded = field.IsExpanded, caption = field.captionText.fontSize,
			option = field.itemText.fontSize, count = field.options.Count, clipped = field.captionText.isTextOverflowing,
			rect = field.captionText.rectTransform.rect.ToString(), needed = field.captionText.GetPreferredValues().ToString(), margin = field.captionText.margin.ToString() });
	}
	var views = new System.Collections.Generic.List<object>();
	var items = new System.Collections.Generic.List<object>();
	foreach (var view in window.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()) {
		var bar = view.verticalScrollbar;
		if (view.name == "Dropdown List") {
			foreach (var item in view.content.GetComponentsInChildren<UnityEngine.UI.Toggle>()) {
				var label = item.GetComponentInChildren<TMPro.TMP_Text>();
				if (label != null) { items.Add(new { label.text, font = label.fontSize, clipped = label.isTextOverflowing, height = ((UnityEngine.RectTransform)item.transform).rect.height }); }
			}
		}
		views.Add(new { name = view.name, content = view.content.rect.height, viewport = view.viewport.rect.height,
			position = view.verticalNormalizedPosition, thumb = bar == null ? -1f : bar.size, shown = bar != null && bar.gameObject.activeInHierarchy,
			trackHeight = bar == null ? 0f : ((UnityEngine.RectTransform)bar.transform).rect.height,
			handleHeight = bar == null ? 0f : bar.handleRect.rect.height });
	}
	var settings = UnityEngine.Resources.Load<UnityEngine.GameObject>("Special/SettingsMenu");
	var bars = new System.Collections.Generic.List<object>();
	foreach (var bar in settings.GetComponentsInChildren<UnityEngine.UI.Scrollbar>(true)) {
		var rect = (UnityEngine.RectTransform)bar.transform;
		bars.Add(new { name = bar.name, direction = bar.direction.ToString(), width = rect.rect.width, size = rect.sizeDelta.ToString(),
			handle = bar.handleRect.sizeDelta.ToString(), persistent = bar.onValueChanged.GetPersistentEventCount(), active = bar.gameObject.activeSelf });
	}
	var parts = new System.Collections.Generic.List<string>();
	for (var i = 0; i < native.transform.childCount; i++) {
		var part = (UnityEngine.RectTransform)native.transform.GetChild(i);
		parts.Add(part.name + ":" + part.rect.ToString() + ":" + part.gameObject.activeSelf);
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, hit = hit == null ? "" : hit.name,
		sourceScroll = native.template.GetComponent<UnityEngine.UI.ScrollRect>() != null,
		sourceBar = native.template.GetComponentInChildren<UnityEngine.UI.Scrollbar>(true) != null,
		fields, views, items, bars, parts });
}))()
