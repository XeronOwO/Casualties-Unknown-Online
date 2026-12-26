// recipe: spawn-entities
// args: mode=s x=n y=n tracked=s
// serves: spawn-entities
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var tracked = {{s:tracked}};
	var x = (int){{n:x}};
	var y = (int){{n:y}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	if (mode == "catalog") {
		var completion = (CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandCompletionSource)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Commands.ICommandCompletionSource));
		var query = (CasualtiesUnknownOnline.Runtime.Session.Content.IEntityPrefabQuery)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Content.IEntityPrefabQuery));
		string[] Options(string line) {
			var options = new System.Collections.Generic.List<string>();
			foreach (var suggestion in completion.Suggest(line)) options.Add(suggestion.Text);
			return options.ToArray();
		}
		var roots = new System.Collections.Generic.List<string>();
		foreach (var root in UnityEngine.Resources.LoadAll<GameObject>("")) {
			var entity = root.GetComponent<BuildingEntity>();
			if (!entity) continue;
			if (root.name != entity.id || root.GetComponent<Item>() || root.GetComponent<SpikeStabberScript>() || root.GetComponent<BearTrap>()) {
				roots.Add(root.name + "/" + entity.id + "/" + entity.requireGround);
			}
		}
		var mixed = new System.Collections.Generic.HashSet<string>(Options("/spawn "));
		var combined = mixed.Contains("casualties_unknown:bandage") && mixed.Contains("casualties_unknown:spikestabber") && !mixed.Contains("entity") && !mixed.Contains("item");
		return System.Text.Json.JsonSerializer.Serialize(new {
			ok = true, count = query.NativeEntries.Count, roots,
			combined, summon = Options("/summon "),
			variant = Options("/summon entity sidestabber"), spike = Options("/spawn spike"), bear = Options("/summon entity bear"),
			wrong = Options("/summon item spikestabber"), bandage = Options("/summon item bandage")
		});
	}
	var world = WorldGeneration.world;
	var spikeCount = 0;
	var bearCount = 0;
	var spikeKey = "";
	var bearKey = "";
	var seated = true;
	var spent = false;
	var triggered = false;
	foreach (var marker in UnityEngine.Object.FindObjectsOfType<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>(true)) {
		if (marker.CellY != y+1 || (marker.CellX != x && marker.CellX != x+2)) continue;
		var building = marker.GetComponent<BuildingEntity>();
		if (!building || building.health < 0.5f) continue;
		var spike = marker.GetComponent<SpikeStabberScript>();
		if (spike && marker.CellX == x) {
			spikeCount++;
			spikeKey = marker.CreationSequence.ToString();
			seated &= building.requireGround && building.blockPlacedOn == world.WorldToBlockPos(new Vector2(x+0.5f,y+0.5f)) && world.GetBlock(building.blockPlacedOn) != 0;
			var latch = typeof(SpikeStabberScript).GetField("activated", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
			if (mode == "trigger" && !(bool)latch.GetValue(spike)) {
				spike.Stab();
				triggered = true;
			}
			spent = (bool)latch.GetValue(spike);
		}
		if (marker.GetComponent<BearTrap>() && marker.CellX == x+2) {
			bearCount++;
			bearKey = marker.CreationSequence.ToString();
			seated &= !building.requireGround || building.blockPlacedOn == world.WorldToBlockPos(new Vector2(x+2.5f,y+0.5f));
		}
	}
	var items = new System.Collections.Generic.List<string>();
	foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>(true)) {
		if (item.id != "bandage") continue;
		var identity = item.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
		if (!identity || identity.Id == 0) continue;
		if (tracked.Length > 0) {
			if (identity.Id.ToString() != tracked) continue;
		} else if (Mathf.Abs(item.transform.position.x-x-1.5f) > 0.8f || Mathf.Abs(item.transform.position.y-y-1.5f) > 1f) continue;
		items.Add(identity.Id.ToString() + "/" + item.condition.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, spikeCount, bearCount, spikeKey, bearKey, seated, spent, triggered, items });
}))()
