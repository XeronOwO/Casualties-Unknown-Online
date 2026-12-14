// recipe: mercenary-route
// args: mode=s
// serves: mercenary-route
// returns: ok, depth, ready, known, cost, xp, pinned, panel, active, baseline, winner, modifier, held, remote, indicator, icon, loose, chipCount, chipId, chipX, chipY, pointed, marker, locked, tracked, bodyInstance
// Only the native eligibility flag is staged. Never change PlayerPrefs or directly apply the recipe or route.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	var world = WorldGeneration.world;
	if (world == null || camera == null || camera.body == null || !world.worldExists || world.generatingWorld) return "{\"ok\":false,\"error\":\"not-live\"}";
	var body = camera.body;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var kernel = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority)) as CasualtiesUnknownOnline.Runtime.Session.Items.ItemKernelAuthority;
	var run = kernel.QueryRun();
	if (run == null) return "{\"ok\":false,\"error\":\"no-run\"}";
	Item scanner;
	var held = body.FindByIdThorough("nanotechscanner", out scanner) && body.HoldingItem(scanner);
	if (mode == "use") {
		if (!held || world.biomeDepth != 0) return "{\"ok\":false,\"error\":\"no-scanner-at-start\"}";
		if (!world.isMercRun) world.canStartMercRun = true;
		body.UseItem(scanner);
		run = kernel.QueryRun();
	}
	if (mode == "close" && camera.craftingPanel.activeSelf) camera.OpenCraftScreen();
	var chipCount = 0;
	var chipId = "0";
	var chipX = 0f;
	var chipY = 0f;
	var pointed = false;
	var locked = false;
	var tracked = false;
	if (world.biomeDepth == 1) {
		foreach (var chip in UnityEngine.Object.FindObjectsOfType<Item>()) {
			if (chip.id != "regenerationchip" || chip.transform.parent != null) continue;
			chipCount++;
			locked = chip.GetComponent<ItemLock>() != null;
			tracked = (UnityEngine.Transform)typeof(WorldGeneration).GetField("chip", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(world) == chip.transform;
			var id = chip.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			if (id != null) chipId = id.Id.ToString();
			chipX = chip.transform.position.x;
			chipY = chip.transform.position.y;
			pointed = camera.chipHeight.HasValue && (camera.chipHeight.Value - new UnityEngine.Vector2(chipX, chipY)).sqrMagnitude < 0.01f;
		}
	}
	var remote = false;
	var loose = 0;
	foreach (var proxy in UnityEngine.Object.FindObjectsOfType<NanoTechScanner>()) {
		if (proxy.transform.parent == null) loose++;
		if (proxy.GetComponent("RemoteCloneRender") != null && proxy.transform.parent != null && proxy.transform.parent.GetComponent<InventorySlot>() != null) remote = true;
	}
	foreach (var recipe in Recipes.recipes) {
		if (recipe.result.id != "mercscarf") continue;
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, depth = (int)world.biomeDepth, ready = !world.generatingWorld && world.worldExists,
			known = recipe.specialKnown, cost = recipe.INT, xp = body.skills.expINT,
			pinned = camera.pinnedRecipe == Recipes.recipes.IndexOf(recipe), panel = camera.craftingPanel.activeSelf,
			active = world.isMercRun && run.MercenaryActive, baseline = run.IsMercRun,
			winner = run.MercenaryActivator.ToString(), modifier = run.Modifier == null ? "none" : run.Modifier.Index.ToString(),
			bodyInstance = body.GetInstanceID(), held, remote, indicator = camera.techScannerHeld, icon = camera.chipIndicatorImage.enabled, loose,
			chipCount, chipId, chipX, chipY, pointed, marker = camera.chipHeight.HasValue, locked, tracked });
	}
	return "{\"ok\":false,\"error\":\"no-recipe\"}";
}))()
