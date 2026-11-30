// recipe: layer-panel-state
// args: none
// serves: layer-end-save-and-exit-native-write (the host panel's visibility rows and the member's hidden choices)
// returns: floor, movement, native Continue button and world state
//
// Reads the end-of-layer panel as the game's own object state: the panel's `activeSelf`, the body position that decides
// the native floor test, the floor line the CUO gate computes from the world's own `halfHeight`
// (`-(float)halfHeight + 3.1`), and the buttons with the native `ContinueRun` and `SaveAndExit` calls.
//
// For an active Continue button, the native UI ray confirms its center is reachable.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null) { return "{\"ok\":false,\"error\":\"no-world\"}"; }
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	var halfHeight = (float)world.halfHeight;
	var floorY = -halfHeight + 3.1f;
	var panel = world.savePanel;
	if (panel == null) { return "{\"ok\":false,\"error\":\"no-layer-panel\"}"; }
	var buttons = panel.GetComponentsInChildren<UnityEngine.UI.Button>(true);
	var choices = 0;
	var visible = false;
	object next = null;
	for (var i = 0; i < buttons.Length; i++) {
		var button = buttons[i];
		var events = button.onClick;
		var matches = false;
		for (var e = 0; e < events.GetPersistentEventCount(); e++) {
			var name = events.GetPersistentMethodName(e);
			if (name != "ContinueRun" && name != "SaveAndExit") continue;
			matches = true;
			if (name == "ContinueRun" && button.gameObject.activeInHierarchy) {
				var rect = (RectTransform)button.transform;
				var canvas = button.GetComponentInParent<Canvas>();
				var point = RectTransformUtility.WorldToScreenPoint(canvas == null ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center));
				var results = UIUtil.GetEventSystemRaycastResults(point);
				var hit = results.Count > 0
					&& (results[0].gameObject == button.gameObject || results[0].gameObject.transform.IsChildOf(rect));
				next = new { x = point.x, y = point.y, hit, interactable = button.IsInteractable() };
			}
			break;
		}
		if (!matches) { continue; }
		choices++;
		if (button.gameObject.activeInHierarchy) { visible = true; }
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, halfHeight, floorY,
		depth = world.biomeDepth, generating = world.generatingWorld, exists = world.worldExists,
		bodyId = body.GetInstanceID(), bodyY = body.transform.position.y, body.alive, body.forceWalk,
		jumpVelocity = body.rb.velocity.y, grounded = body.grounded,
		allowMovement = WorldGeneration.GetRunSettingBool("allowlayerendmovement"),
		panelActive = panel.activeInHierarchy, choices, choicesVisible = visible, next });
}))()
