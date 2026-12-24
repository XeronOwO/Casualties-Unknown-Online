// recipe: native-input-state
// args: none
// serves: remote-backpack-nested, body-pose-ownership
// returns: ok, handleInputEntries, keyQueries, keyDownAnswers, keyHeldAnswers, modalOpen, paused, toggleInventory, staged, radial, trail, console, customizing, crafting, trading, forceNoMovement, minigame, frame, wantsJumpInput, grounded, standing, movingAllowed, forceWalk, jumpVelocity, bodyY, actualJumpSpeed, liquidSlipTime, jumpCooldown, timeScale, fixedDeltaTime, gravityY, gravityScale
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var input = System.Type.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput, CasualtiesUnknownOnline.Acceptance", true);
	var patches = input.Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.InputQueryPatches", true);
	var read = new System.Func<string, object>((name) => patches.GetProperty(name, flags).GetValue(null, null));
	var adapter = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly;
	var bridge = adapter.GetType("CasualtiesUnknownOnline.GameAdapter.PatchBridge", true);
	var surface = bridge.GetProperty("SessionSurface", flags).GetValue(null, null);
	if (surface == null) return "{\"ok\":false,\"error\":\"no-session-surface\"}";
	var key = KeyBinds.GetBind("toggleinventory");
	var camera = PlayerCamera.main;
	var game = MinigameBase.main.currentMinigame;
	var body = camera.body;
	var bodyFields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
	var jumpCooldown = typeof(Body).GetField("jumpCooldown", bodyFields);
	var movingAllowed = typeof(Body).GetField("movingAllowed", bodyFields);
	var staged = (string)input.GetMethod("DescribeKey", flags).Invoke(null, new object[] { key });
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, handleInputEntries = read("HandleInputEntries"),
		keyQueries = read("KeyQueries"), keyDownAnswers = read("KeyDownAnswers"), keyHeldAnswers = read("KeyHeldAnswers"),
		modalOpen = surface.GetType().GetProperty("IsOnlineUiModalOpen").GetValue(surface, null), paused = PauseHandler.paused,
		console = ConsoleScript.instance != null && ConsoleScript.instance.active, customizing = camera.itemCustomizer.activeSelf,
		crafting = camera.craftingPanel.activeSelf, trading = camera.tradeMenu.activeSelf, forceNoMovement = camera.body.forceNoMovement,
		minigame = game == null ? "none" : game.GetType().Name,
		toggleInventory = key.ToString(), staged, radial = camera.radialOpen, trail = read("TrailText"),
		frame = UnityEngine.Time.frameCount, wantsJumpInput = camera.wantsJumpInput,
		grounded = body.grounded, standing = body.standing, movingAllowed = movingAllowed?.GetValue(body),
		forceWalk = body.forceWalk, jumpVelocity = body.rb.velocity.y, bodyY = body.transform.position.y,
		actualJumpSpeed = body.actualJumpSpeed, liquidSlipTime = body.liquidSlipTime,
		jumpCooldown = jumpCooldown?.GetValue(body), timeScale = UnityEngine.Time.timeScale,
		fixedDeltaTime = UnityEngine.Time.fixedDeltaTime, gravityY = UnityEngine.Physics2D.gravity.y,
		gravityScale = body.rb.gravityScale
	});
}))()
