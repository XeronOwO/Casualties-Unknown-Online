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
				var rect = (UnityEngine.RectTransform)button.transform;
				var canvas = button.GetComponentInParent<UnityEngine.Canvas>();
				var point = UnityEngine.RectTransformUtility.WorldToScreenPoint(canvas == null ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center));
				bool Hits(UnityEngine.Vector2 at) {
					var results = UIUtil.GetEventSystemRaycastResults(at);
					return results.Count > 0
						&& (results[0].gameObject == button.gameObject || results[0].gameObject.transform.IsChildOf(rect));
				}
				next = new { x = point.x, y = point.y, hit = Hits(point), pointerHit = Hits(UnityEngine.Input.mousePosition),
					interactable = button.IsInteractable() };
			}
			break;
		}
		if (!matches) { continue; }
		choices++;
		if (button.gameObject.activeInHierarchy) { visible = true; }
	}
	const System.Reflection.BindingFlags instanceFields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var regen = typeof(WorldGeneration).GetField("doingRegen", instanceFields);
	var jumpCooldown = typeof(Body).GetField("jumpCooldown", instanceFields);
	var movingAllowed = typeof(Body).GetField("movingAllowed", instanceFields);
	var rules = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services?.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.HostRules.IHostRules))
		as CasualtiesUnknownOnline.Runtime.Session.HostRules.IHostRules;
	var sync = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services?.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl))
		as CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl;
	var remote = sync != null && sync.RemotePlayers.Count == 1 ? sync.RemotePlayers[0] : null;
	float? remoteY = null;
	if (remote != null && remote.StateReceivedMs != int.MinValue && remote.Alive) { remoteY = remote.Position.Y; }
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, halfHeight, floorY, frame = UnityEngine.Time.frameCount,
		depth = world.biomeDepth, generating = world.generatingWorld, regenerating = regen != null && (bool)regen.GetValue(world), exists = world.worldExists,
		bodyId = body.GetInstanceID(), bodyX = body.transform.position.x, bodyY = body.transform.position.y, remoteY, body.alive, body.forceWalk,
		jumpVelocity = body.rb.velocity.y, grounded = body.grounded, body.standing, body.isRight, body.crouchAmount, body.attackCooldown,
		noClip = ConsoleScript.instance && ConsoleScript.instance.noClip, simulated = body.rb.simulated,
		jumpCooldown = jumpCooldown?.GetValue(body), movingAllowed = movingAllowed?.GetValue(body),
		jumpRequested = PlayerCamera.main.wantsJumpInput,
		allowMovement = WorldGeneration.GetRunSettingBool("allowlayerendmovement"), requiredShare = rules?.LayerCompleteLivingShare,
		panelActive = panel.activeInHierarchy, choices, choicesVisible = visible, next });
}))()
