// recipe: lab-surgery
// args: mode=s
// Stages the cargo, escape start, entrance and anesthesia before the input check.
// During surgery this recipe only observes the game. The runner supplies native binds and pointer motion.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var lab = EndLabScript.instance;
	var camera = PlayerCamera.main;
	var body = camera != null ? camera.body : null;
	if (lab == null || body == null || WorldGeneration.world == null || WorldGeneration.world.biomeDepth != 11) {
		return "{\"ok\":false,\"error\":\"no-live-lab\"}";
	}
	if (mode == "supplies") {
		int doses = 0, exposed = 0, locked = 0;
		var stacked = lab.injector != null;
		foreach (var dose in UnityEngine.Object.FindObjectsOfType<WaterContainerItem>()) {
			if (dose.transform.parent != null || dose.AmountOf("localanesthetic") != 347f) { continue; }
			++doses;
			stacked &= lab.injector != null && (dose.transform.position - lab.injector.transform.position).sqrMagnitude < 0.0001f;
			if (dose.GetComponent<ItemLock>() != null && dose.GetComponent<Rigidbody2D>().constraints == RigidbodyConstraints2D.FreezeAll) { ++locked; }
			if (dose.GetComponent<Collider2D>().enabled && dose.GetComponent<SpriteRenderer>().enabled) { ++exposed; }
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, doses, exposed, locked, stacked });
	}
	if (mode == "start" && !lab.doingEscape) {
		body.EmbedCargo();
		lab.BeginEscapeSequence();
	}
	if (mode == "entrance" && lab.doingEscape && !lab.doTimer && !lab.canStartSurgery) {
		body.transform.position = new Vector3(250, 234, 0);
		body.rb.velocity = Vector2.zero;
		Physics2D.SyncTransforms();
	}
	if (mode == "anesthesia" && lab.doTimer && !lab.canStartSurgery) {
		CoUtils.instance.DoTimedOp("localanestheticDownTorso", () => {}, 180);
	}

	var device = lab.surgicalDevice;
	var view = Camera.main;
	var target = view.WorldToScreenPoint(device != null ? device.transform.position : body.transform.position);
	var pointer = view.ScreenToWorldPoint(Input.mousePosition);
	var hover = Physics2D.OverlapPoint(pointer, LayerMask.GetMask("Item", "Ground", "Descriptor", "Limb"));
	var pickup = Physics2D.OverlapPoint(pointer, LayerMask.GetMask("Item"));
	if (pickup == null) pickup = Physics2D.OverlapPoint(pointer, LayerMask.GetMask("Body", "Limb"));
	if (pickup == null) pickup = Physics2D.OverlapPoint(pointer, LayerMask.GetMask("Descriptor", "Ground"));
	var raysAtPointer = UIUtil.GetEventSystemRaycastResults(null);
	var usable = device != null ? device.GetComponent<UsableObject>() : null;
	var main = MinigameBase.main;
	var game = main != null ? main.currentMinigame as CargoMinigame : null;
	var offset = Vector2.zero;
	var heldIndex = -1;
	var hoveredIndex = -1;
	var hitNames = new System.Collections.Generic.List<string>();
	var targets = new System.Collections.Generic.List<object>();
	if (game != null) {
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
		var held = typeof(CargoMinigame).GetField("held", flags).GetValue(game) as RectTransform;
		offset = (Vector2)typeof(CargoMinigame).GetField("heldOffset", flags).GetValue(game);
		heldIndex = held != null ? held.GetSiblingIndex() : -1;
		var rays = UIUtil.GetEventSystemRaycastResults(main.handTransform.position);
		foreach (var ray in rays) {
			hitNames.Add(ray.gameObject.name);
		}
		var top = rays.Count > 0 ? rays[0].gameObject.transform : null;
		hoveredIndex = top != null && top.parent == main.spawnedMiniGame ? top.GetSiblingIndex() : -1;
		foreach (var index in new[] { 0, 1, 2, 3, 4, 6, 7 }) {
			var control = (RectTransform)main.spawnedMiniGame.GetChild(index);
			targets.Add(new { index, x = control.localPosition.x, y = control.localPosition.y,
				active = control.GetComponent<UnityEngine.UI.Image>().raycastTarget });
		}
	}
	var center = main != null ? main.minigameScreen.position : Vector3.zero;
	const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var queued = lab.announcer != null ? typeof(Talker).GetField("currentString", fields)?.GetValue(lab.announcer) as string : null;
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, bodyId = body.GetInstanceID(), bodyX = body.transform.position.x, bodyY = body.transform.position.y,
		escape = lab.doingEscape, cargo = body.hasCargo, timer = lab.doTimer, ready = lab.canStartSurgery,
		darkening = GlobalDark.main != null && GlobalDark.main.IsDarkening(),
		doorUnlocked = !lab.surgeryDoor.forceDisable,
		announced = lab.announcerUi != null && !string.IsNullOrEmpty(lab.announcerUi.text),
		escapeClock = (float)typeof(EndLabScript).GetField("timeSinceEscape", fields).GetValue(lab),
		unityTime = Time.time, scaleTime = Time.timeScale, delta = Time.deltaTime, unscaled = Time.unscaledDeltaTime,
		maxDelta = Time.maximumDeltaTime, capture = Time.captureDeltaTime, brainDying = body.brainDying, cutscene = WorldGeneration.world.cutsceneActive,
		announcerEnabled = lab.announcer != null && lab.announcer.isActiveAndEnabled,
		announcerQueued = queued?.Length ?? 0, announcerAge = lab.announcer != null ? typeof(Talker).GetField("timeSinceTalked", fields)?.GetValue(lab.announcer) : null,
		deviceX = device != null ? device.transform.position.x : 0f,
		deviceY = device != null ? device.transform.position.y : 0f,
		screenX = target.x, screenY = target.y,
		deviceHovered = hover != null && device != null && hover.gameObject == device.gameObject,
		deviceUsable = usable != null && Vector2.Distance(body.transform.position, usable.transform.position) < 10f * usable.rangeMultiplier,
		pickupTarget = pickup != null ? pickup.gameObject.name : null,
		pickupBlocksDevice = pickup == null || pickup.CompareTag("Player") || pickup.GetComponent<Item>() != null,
		uiHits = raysAtPointer.Count, radialOpen = camera.radialOpen, conscious = body.conscious, allowUseItem = body.allowUseItem,
		paused = PauseHandler.paused, frame = Time.frameCount,
		stage = game != null ? game.stage : -1, heldIndex, hoveredIndex,
		panelSettled = game != null && main.minigameScreen.anchoredPosition.sqrMagnitude <= 4f,
		offsetX = offset.x, offsetY = offset.y, centerX = center.x, centerY = center.y,
		handX = main != null ? main.handPos.x : 0f, handY = main != null ? main.handPos.y : 0f,
		scale = PlayerCamera.uiScale, targets, hitNames
	});
}))()
