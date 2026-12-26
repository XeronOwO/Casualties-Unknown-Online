// recipe: mercenary-route
// args: mode=s
// serves: mercenary-route
// returns: ok, depth, ready, known, cost, xp, pinned, panel, active, baseline, winner, modifier, held, remote, indicator, icon, loose, chipCount, chipIds, positions, exposed, visible, frozen, looseChips, chipId, chipX, chipY, pointed, marker, locked, tracked, bodyInstance, inRange, checkedCount, width, height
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
	// One frame, off the map. No Start hook, inventory mutation or network publication.
	// Use native chip prefabs and the production site projection in reverse arrival order.
	if (mode == "pile") {
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
		var siteType = typeof(CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.WorldGen.MercenaryChipSite");
		var site = System.Activator.CreateInstance(siteType, true);
		var chipField = typeof(WorldGeneration).GetField("chip", flags);
		var savedChip = chipField.GetValue(world);
		var savedMarker = camera.chipHeight;
		var samples = new UnityEngine.GameObject[32];
		var at = new UnityEngine.Vector2(0f, world.halfHeight + 64f);
		var mask = UnityEngine.LayerMask.GetMask("Item");
		try {
			for (var i = samples.Length - 1; i >= 0; --i) {
				var sample = UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<UnityEngine.GameObject>("regenerationchip"), at, UnityEngine.Quaternion.identity);
				samples[i] = sample;
				var item = sample.GetComponent<Item>();
				var frozenChip = sample.AddComponent<ItemLock>();
				typeof(ItemLock).GetMethod("Start", flags).Invoke(frozenChip, null);
				if (item.rb.constraints != UnityEngine.RigidbodyConstraints2D.FreezeAll) return "{\"ok\":false,\"error\":\"unfrozen\"}";
				siteType.GetMethod("Observe", flags).Invoke(site, new object[] { (ulong)i + 1UL, item });
			}
			siteType.GetMethod("Refresh", flags).Invoke(site, null);
			UnityEngine.Physics2D.SyncTransforms();
			var bounds = samples[0].GetComponent<UnityEngine.Collider2D>().bounds;
			for (var i = 0; i < samples.Length; i++) {
				var hits = UnityEngine.Physics2D.OverlapPointAll(bounds.center, mask);
				if (hits.Length != 1 || hits[0].gameObject != samples[i] || (UnityEngine.Transform)chipField.GetValue(world) != samples[i].transform) {
					return System.Text.Json.JsonSerializer.Serialize(new { ok = false, error = "hit-count", index = i, hits = hits.Length });
				}
				siteType.GetMethod("PickedUp", flags).Invoke(site, new object[] { (ulong)i + 1UL });
			}
			var empty = UnityEngine.Physics2D.OverlapPointAll(bounds.center, mask).Length == 0 && !camera.chipHeight.HasValue;
			return System.Text.Json.JsonSerializer.Serialize(new { ok = empty, checkedCount = samples.Length, width = bounds.size.x, height = bounds.size.y });
		}
		finally {
			chipField.SetValue(world, savedChip);
			camera.SetChipIndicatorPos(savedMarker);
			for (var i = 0; i < samples.Length; i++) {
				if (samples[i] == null) continue;
				samples[i].SetActive(false);
				UnityEngine.Object.Destroy(samples[i]);
			}
		}
	}
	var inRange = false;
	var chipCount = 0;
	var positions = new System.Collections.Generic.HashSet<UnityEngine.Vector2>();
	var chipIds = new System.Collections.Generic.SortedSet<ulong>();
	var exposed = 0;
	var visible = 0;
	var frozen = 0;
	var looseChips = 0;
	var chipId = "0";
	var chipX = 0f;
	var chipY = 0f;
	var pointed = false;
	var locked = false;
	var tracked = false;
	if (world.biomeDepth == 1) {
		foreach (var chip in UnityEngine.Object.FindObjectsOfType<Item>()) {
			if (chip.id != "regenerationchip" || chip.transform.parent != null) continue;
			if (chip.GetComponent<ItemLock>() == null) { looseChips++; continue; }
			if (chip.GetComponent<UnityEngine.Collider2D>().enabled) exposed++;
			if (chip.GetComponent<UnityEngine.SpriteRenderer>().enabled) visible++;
			if (chip.rb.constraints == UnityEngine.RigidbodyConstraints2D.FreezeAll) frozen++;
			chipCount++;
			positions.Add(chip.transform.position);
			var id = chip.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
			if (id != null && id.Id != 0) chipIds.Add(id.Id);
			if ((UnityEngine.Transform)typeof(WorldGeneration).GetField("chip", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(world) != chip.transform) continue;
			tracked = true;
			inRange = chip.rb.simulated && chip.GetComponent<UnityEngine.Collider2D>().enabled;
			locked = chip.GetComponent<ItemLock>() != null;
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
			chipCount, chipIds = string.Join(",", chipIds), positions = positions.Count, exposed, visible, frozen, looseChips, inRange, chipId, chipX, chipY, pointed, marker = camera.chipHeight.HasValue, locked, tracked });
	}
	return "{\"ok\":false,\"error\":\"no-recipe\"}";
}))()
