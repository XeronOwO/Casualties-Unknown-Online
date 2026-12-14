// recipe: nested-backpack
// args: mode=s outer=s inner=s sibling=s wanted=s zoom=n
// serves: remote-backpack-nested
// returns: ok, carried, nested, siblingInside, innerCount, conscious, focused, readOnly, radial, panel,
//          container, owner, drag, slots, weight, x, y, hit, zoom, error
// Fixture setup uses native LoadItem and sets the test camera for centred and top-edge controls.
// The interaction still uses the real radial, raycasts, dragged object and native unload buttons.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var outerId = ulong.Parse({{s:outer}});
	var innerId = ulong.Parse({{s:inner}});
	var siblingId = ulong.Parse({{s:sibling}});
	var wanted = {{s:wanted}};
	var zoom = (float)({{n:zoom}});
	var cam = PlayerCamera.main;
	if (cam == null || cam.body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	var adapter = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
	var marker = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteInventoryItemId", true);
	var view = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.RemoteBackpackView", true);
	const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags stat = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var idField = marker.GetField("Id", instance);
	var ownerField = marker.GetField("OwnerSteamId", instance);
	var idOf = new System.Func<Item, string>(item => {
		var m = item == null ? null : item.GetComponent(marker);
		return m == null ? "0" : idField.GetValue(m).ToString();
	});
	var ownerOf = new System.Func<Item, string>(item => {
		var m = item == null ? null : item.GetComponent(marker);
		return m == null ? "0" : ownerField.GetValue(m).ToString();
	});
	if (mode == "center") return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = UnityEngine.Screen.width * 0.5f, y = UnityEngine.Screen.height * 0.5f });
	if (mode == "edge-camera" || mode == "restore-camera") {
		cam.isFreecam = mode == "edge-camera";
		if (cam.isFreecam) {
			// Stage a 32%-of-viewport offset without moving either body or the UI.
			ConsoleScript.instance.freecamPos = (UnityEngine.Vector2)cam.body.transform.position
				- UnityEngine.Vector2.up * (UnityEngine.Camera.main.orthographicSize * 0.64f);
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true });
	}
	if (mode == "zoom") {
		var camera = UnityEngine.Camera.main;
		var previous = camera.orthographicSize;
		if (zoom > 0f) camera.orthographicSize = zoom;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, zoom = previous });
	}
	if (mode == "seed" || mode == "owner") {
		Item outer, inner, sibling;
		if (!CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(outerId, out outer)
			|| !CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(innerId, out inner)
			|| !CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId.TryFindItem(siblingId, out sibling))
			return "{\"ok\":false,\"error\":\"fixture-item-missing\"}";
		var outerBox = outer.GetComponent<Container>();
		var innerBox = inner.GetComponent<Container>();
		if (outerBox == null || innerBox == null || !outer.transform.IsChildOf(cam.body.transform))
			return "{\"ok\":false,\"error\":\"invalid-outer\"}";
		if (mode == "seed") {
			if (!inner.transform.IsChildOf(cam.body.transform) || !sibling.transform.IsChildOf(cam.body.transform)
				|| innerBox.transform.childCount != 0 || !outerBox.CanHoldItem(inner))
				return "{\"ok\":false,\"error\":\"invalid-inner\"}";
			outerBox.LoadItem(inner);
			if (inner.transform.parent != outerBox.transform || !outerBox.CanHoldItem(sibling))
				return "{\"ok\":false,\"error\":\"fixture-load-refused\"}";
			outerBox.LoadItem(sibling);
		}
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, carried = outer.transform.IsChildOf(cam.body.transform),
			nested = inner.transform.parent == outerBox.transform, siblingInside = sibling.transform.parent == outerBox.transform,
			innerCount = innerBox.transform.childCount, conscious = cam.body.conscious });
	}
	var current = cam.currentContainer;
	var currentItem = current == null ? null : current.GetComponent<Item>();
	if (mode == "viewport") {
		var focusedBody = view.GetProperty("FocusedBody", stat).GetValue(null) as Body;
		if (focusedBody == null) return "{\"ok\":false,\"error\":\"remote-body-not-ready\"}";
		var screen = UnityEngine.Camera.main.WorldToScreenPoint(focusedBody.transform.position);
		var panel = cam.containerMenu.GetComponent<UnityEngine.RectTransform>();
		var bounds = new[] { float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, float.NegativeInfinity };
		var corners = new UnityEngine.Vector3[4];
		System.Action<UnityEngine.RectTransform> read = rect => {
			rect.GetWorldCorners(corners);
			foreach (var p in corners) {
				bounds[0] = UnityEngine.Mathf.Min(bounds[0], p.x); bounds[1] = UnityEngine.Mathf.Min(bounds[1], p.y);
				bounds[2] = UnityEngine.Mathf.Max(bounds[2], p.x); bounds[3] = UnityEngine.Mathf.Max(bounds[3], p.y);
			}
		};
		var visible = panel.gameObject.activeInHierarchy && panel.localScale.x >= 0.98f;
		if (visible) {
			read((UnityEngine.RectTransform)cam.containerText.transform.parent);
			foreach (var slot in cam.containerUnloadButtons)
				if (slot != null && slot.activeInHierarchy) read((UnityEngine.RectTransform)slot.transform);
		}
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, edge = screen.y / UnityEngine.Screen.height, anchorY = cam.radialMenu.position.y, uiScale = PlayerCamera.uiScale,
			targetY = screen.y, width = UnityEngine.Screen.width, height = UnityEngine.Screen.height,
			content = visible ? bounds : null, contained = visible && bounds[0] >= -1f && bounds[1] >= -1f
				&& bounds[2] <= UnityEngine.Screen.width + 1f && bounds[3] <= UnityEngine.Screen.height + 1f });
	}
	if (mode == "read") {
		var slots = new System.Collections.Generic.List<string>();
		foreach (var go in cam.containerUnloadButtons) {
			var button = go == null ? null : go.GetComponent<InvButton>();
			var item = button == null ? null : button.refItem;
			if (item != null && button.gameObject.activeInHierarchy && button.itemImg.enabled)
				slots.Add(idOf(item) + ":" + item.id + ":" + ownerOf(item));
		}
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, focused = view.GetProperty("FocusedSteamId", stat).GetValue(null).ToString(),
			readOnly = (bool)view.GetProperty("IsReadOnly", stat).GetValue(null), radial = cam.radialOpen,
			panel = cam.containerMenu.activeInHierarchy, container = idOf(currentItem), owner = ownerOf(currentItem),
			drag = idOf(cam.dragItem), slots, weight = cam.containerText.text, zoom = cam.containerMenu.transform.localScale.x,
			radialScale = cam.radialMenu.localScale.x, frame = UnityEngine.Time.frameCount, dt = UnityEngine.Time.unscaledDeltaTime,
			cameraEnabled = cam.isActiveAndEnabled });
	}
	if (mode == "point" || mode == "hit") {
		if (UnityEngine.EventSystems.EventSystem.current == null || !cam.radialOpen || cam.radialMenu.localScale.x < 0.98f
			|| (current != null && cam.containerMenu.transform.localScale.x < 0.98f))
			return System.Text.Json.JsonSerializer.Serialize(new {
				ok = false, error = "panel-not-ready", focused = view.GetProperty("FocusedSteamId", stat).GetValue(null).ToString(),
				radial = cam.radialOpen, radialScale = cam.radialMenu.localScale.x, panel = cam.containerMenu.activeInHierarchy,
				containerScale = cam.containerMenu.transform.localScale.x, eventSystem = UnityEngine.EventSystems.EventSystem.current != null
			});
		var firstHit = new System.Func<UnityEngine.Vector2, bool, string>((point, actualInput) => {
			var hits = UIUtil.GetEventSystemRaycastResults(point);
			foreach (var hit in hits) {
				var label = hit.gameObject.GetComponent<ItemLabel>();
				if (label != null) return idOf(label.refItem);
				var button = hit.gameObject.GetComponent<InvButton>();
				if (button == null) continue;
				var distance = UnityEngine.Vector2.Distance(cam.radialMenu.position, point) / PlayerCamera.uiScale;
				// For a candidate point, mirror InvButton.Overlaps' annulus; for the staged cursor, ask the game itself.
				if (actualInput ? button.Overlaps(hits) : !button.centerButtons || (distance > 152f && distance <= 281f))
					return idOf(button.GetItem());
			}
			return "0";
		});
		if (mode == "hit") {
			var pointer = UnityEngine.Input.mousePosition;
			return System.Text.Json.JsonSerializer.Serialize(new { ok = true, hit = firstHit(pointer, true),
				frame = UnityEngine.Time.frameCount, x = pointer.x, y = pointer.y, drag = idOf(cam.dragItem) });
		}
		var candidates = current != null && wanted != outerId.ToString()
			? cam.containerMenu.GetComponentsInChildren<InvButton>(false) : cam.radialMenu.GetComponentsInChildren<InvButton>(false);
		foreach (var button in candidates) {
			if (!button.isActiveAndEnabled || idOf(button.GetItem()) != wanted) continue;
			var canvas = button.GetComponentInParent<UnityEngine.Canvas>();
			var rect = button.GetComponent<UnityEngine.RectTransform>();
			if (rect == null || canvas == null) continue;
			var root = canvas.rootCanvas;
			var screen = UnityEngine.RectTransformUtility.WorldToScreenPoint(root.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : root.worldCamera, rect.TransformPoint(rect.rect.center));
			if (screen.x > 0 && screen.x < UnityEngine.Screen.width && screen.y > 0 && screen.y < UnityEngine.Screen.height && firstHit(screen, false) == wanted)
				return System.Text.Json.JsonSerializer.Serialize(new { ok = true, x = screen.x, y = screen.y });
		}
		return "{\"ok\":false,\"error\":\"no-visible-native-hit\"}";
	}
	return "{\"ok\":false,\"error\":\"unknown-mode\"}";
}))()
