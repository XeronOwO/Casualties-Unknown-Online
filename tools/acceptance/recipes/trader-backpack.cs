// recipe: trader-backpack
// args: mode=s bag=s
// serves: trader-backpack
// returns: ok, frame, hit, x, y, trade, crafting, ring, bag, content, close, drag, armed, clicks, edge, offset
// The driver stages the pointer and presses the native bind. The two aim reads never open a menu.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var wanted = {{s:bag}};
	var cam = PlayerCamera.main;
	var scene = UnityEngine.Camera.main;
	var world = WorldGeneration.world;
	if (cam == null || cam.body == null || scene == null || world == null || world.generatingWorld || !world.worldExists)
		return "{\"ok\":false,\"error\":\"no-live-world\"}";
	var body = cam.body;
	var frame = UnityEngine.Time.frameCount;
	var pointer = (UnityEngine.Vector2)UnityEngine.Input.mousePosition;
	var center = new UnityEngine.Vector2(UnityEngine.Screen.width * 0.5f, UnityEngine.Screen.height * 0.5f);
	var visible = new System.Func<UnityEngine.Vector2, bool>(p => p.x > 0 && p.y > 0 && p.x < UnityEngine.Screen.width && p.y < UnityEngine.Screen.height);
	var idOf = new System.Func<UnityEngine.Component, string>(obj => {
		var marker = obj == null ? null : obj.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		return marker == null ? "0" : marker.Id.ToString();
	});
	var screenPoint = new System.Func<UnityEngine.Component, UnityEngine.Vector2>(obj => {
		var rect = obj.GetComponent<UnityEngine.RectTransform>();
		var root = obj.GetComponentInParent<UnityEngine.Canvas>().rootCanvas;
		return UnityEngine.RectTransformUtility.WorldToScreenPoint(root.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay ? null : root.worldCamera, rect.TransformPoint(rect.rect.center));
	});
	if (mode == "trader") {
		// OnWillRenderObject selects the current trader. HandleWorldHover and TryPickupFromWorld
		// consult different masks, so aiming only at the actor's origin can pick up a foreground item.
		var trader = cam.currentTrader;
		if (trader == null || trader.hostile || !body.conscious || !body.allowUseItem || cam.radialOpen
			|| cam.radialMenu.gameObject.activeSelf || cam.tradeMenu.activeSelf || cam.dragItem != null)
			return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "trader-not-ready", selected = trader != null, frame });
		var usable = trader.GetComponent<UsableObject>();
		if (usable == null || trader.GetComponent<BuildingEntity>() == null
			|| UnityEngine.Vector2.Distance(body.transform.position, usable.transform.position) >= 10f * usable.rangeMultiplier)
			return "{\"ok\":false,\"error\":\"trader-out-of-reach\"}";
		var hover = UnityEngine.LayerMask.GetMask("Item", "Ground", "Descriptor", "Limb");
		var blocking = UnityEngine.LayerMask.GetMask("Item", "Body", "Limb");
		var hitsTrader = new System.Func<UnityEngine.Vector2, bool>(p => {
			if (!visible(p) || UIUtil.GetEventSystemRaycastResults(p).Count != 0) return false;
			var at = (UnityEngine.Vector2)scene.ScreenToWorldPoint(p);
			var collider = UnityEngine.Physics2D.OverlapPoint(at, hover);
			return collider != null && collider.gameObject == trader.gameObject && UnityEngine.Physics2D.OverlapPoint(at, blocking) == null;
		});
		if (hitsTrader(pointer)) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, hit = true, frame, x = pointer.x, y = pointer.y });
		var fractions = new[] { 0f, 0.5f, -0.5f, 0.8f, -0.8f };
		foreach (var shape in trader.GetComponents<UnityEngine.Collider2D>()) {
			if (!shape.enabled) continue;
			var bounds = shape.bounds;
			foreach (var y in fractions) foreach (var x in fractions) {
				var at = bounds.center + new UnityEngine.Vector3(bounds.extents.x * x, bounds.extents.y * y, 0f);
				var p = scene.WorldToScreenPoint(at);
				if (hitsTrader(p)) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, hit = false, frame, x = p.x, y = p.y });
			}
		}
		return "{\"ok\":false,\"error\":\"no-unobstructed-trader-point\"}";
	}
	if (mode == "slot") {
		var hits = UIUtil.GetEventSystemRaycastResults(null);
		var hit = false;
		foreach (var ray in hits) {
			if (ray.gameObject.GetComponent<ItemLabel>() != null) break;
			var button = ray.gameObject.GetComponent<InvButton>();
			if (button == null || !button.Overlaps(hits)) continue;
			hit = button.isBody && idOf(button.GetItem()) == wanted;
			break;
		}
		foreach (var button in cam.radialMenu.GetComponentsInChildren<InvButton>(false)) {
			if (!button.isBody || !button.isActiveAndEnabled || idOf(button.GetItem()) != wanted) continue;
			var p = screenPoint(button);
			if (visible(p)) return System.Text.Json.JsonSerializer.Serialize(new { ok = true, hit, frame, x = p.x, y = p.y });
		}
		return "{\"ok\":false,\"error\":\"no-visible-bag-slot\"}";
	}
	if (mode == "reset") {
		if (cam.tradeMenu.activeSelf) cam.ToggleTradeMenu();
		if (cam.craftingPanel.activeSelf) cam.OpenCraftScreen();
		if (cam.containerMenu.activeSelf) cam.CloseContainer();
		cam.radialOpen = false;
	} else if (mode == "craft") {
		if (!body.alive || cam.woundView.activeSelf || world.cutsceneActive)
			return "{\"ok\":false,\"error\":\"craft-already-blocked\"}";
		cam.OpenCraftScreen();
	} else if (mode == "close-bag") {
		var close = cam.traderContainerClose.GetComponentInChildren<UnityEngine.UI.Button>();
		if (close == null || !close.isActiveAndEnabled || !close.IsInteractable() || !visible(screenPoint(close)))
			return "{\"ok\":false,\"error\":\"no-active-close-button\"}";
		var results = UIUtil.GetEventSystemRaycastResults(screenPoint(close));
		if (results.Count == 0 || results[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>() != close)
			return "{\"ok\":false,\"error\":\"close-button-obscured\"}";
		close.onClick.Invoke();
	} else if (mode == "close-trade" && cam.tradeMenu.activeSelf) {
		cam.ToggleTradeMenu();
	} else if (mode != "read") {
		return "{\"ok\":false,\"error\":\"invalid-panel-action\"}";
	}
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance");
	if (recorder == null) return "{\"ok\":false,\"error\":\"no-recorder\"}";
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
	var clip = cam.uiSounds[(int)PlayerCamera.UISoundType.Click].name;
	var clicks = (int)recorder.GetMethod("CountAt", flags).Invoke(null, new object[] { clip, UnityEngine.Vector2.zero });
	var armed = (bool)recorder.GetProperty("Enabled", flags).GetValue(null, null);
	var content = "0";
	if (cam.containerMenu.activeInHierarchy && cam.containerMenu.transform.localScale.x >= 0.98f && cam.containerUnloadButtons.Count == 1) {
		var button = cam.containerUnloadButtons[0].GetComponent<InvButton>();
		if (button != null && button.isActiveAndEnabled && button.itemImg.enabled && visible(screenPoint(button))) content = idOf(button.refItem);
	}
	var bodyScreen = (UnityEngine.Vector2)scene.WorldToScreenPoint(body.transform.position);
	var position = body.transform.position;
	var ring = cam.radialOpen && cam.radialMenu.gameObject.activeInHierarchy && cam.radialMenu.localScale.x >= 0.98f && visible(cam.radialMenu.position);
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, frame, armed, clicks, clip, trade = cam.tradeMenu.activeSelf, crafting = cam.craftingPanel.activeSelf, ring,
		panel = cam.containerMenu.activeInHierarchy, bag = idOf(cam.currentContainer), content, close = cam.traderContainerClose.activeInHierarchy,
		drag = idOf(cam.dragItem), x = position.x, y = position.y, body.forceWalk, halfHeight = world.halfHeight,
		edge = body.alive && visible(bodyScreen) && UnityEngine.Mathf.Abs(position.y) >= world.halfHeight - 20f,
		bodyOffset = UnityEngine.Vector2.Distance(bodyScreen, center), offset = UnityEngine.Vector2.Distance(cam.radialMenu.position, center) });
}))()
