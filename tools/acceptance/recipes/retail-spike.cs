// recipe: retail-spike
// args: mode=s site=s
// serves: retail-layer-5
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var site = {{s:site}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var world = WorldGeneration.world;
	var recorder = System.Type.GetType("CasualtiesUnknownOnline.Acceptance.SoundPlayRecorder, CasualtiesUnknownOnline.Acceptance", true);
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
	if (mode == "stop" || mode == "arm") {
		recorder.GetMethod(mode == "stop" ? "Stop" : "Start", flags).Invoke(null, null);
		return "{\"ok\":true}";
	}
	var latch = typeof(SpikeStabberScript).GetField("activated", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
	var sites = new System.Collections.Generic.List<string>();
	SpikeStabberScript current = null;
	var count = 0;
	foreach (var spike in UnityEngine.Object.FindObjectsOfType<SpikeStabberScript>(true)) {
		var building = spike.GetComponent<BuildingEntity>();
		if (building == null || spike.gameObject.name != "spikestabber(Clone)" || spike.GetComponent<CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation>() != null) continue;
		var at = spike.transform.position;
		var support = building.blockPlacedOn;
		var id = support.x + "," + support.y + "," + at.x.ToString("R", inv) + "," + at.y.ToString("R", inv) + "," + spike.sound;
		if (mode == "find") {
			var block = world.GetBlock(support);
			if (!spike.gameObject.activeInHierarchy || !building.requireGround || building.indestructible || building.health < 0.5f || block == 0
				|| world.GetBlockInfo(block).health > 1000f || (bool)latch.GetValue(spike)) continue;
			sites.Add(id);
		} else if (id == site) { current = spike; count++; }
	}
	if (mode == "find") return System.Text.Json.JsonSerializer.Serialize(new { ok = true, sites });
	var parts = site.Split(',');
	var cell = new Vector2Int(int.Parse(parts[0], inv), int.Parse(parts[1], inv));
	var target = new Vector2(float.Parse(parts[2], inv), float.Parse(parts[3], inv));
	if (mode == "guest-contact") {
		if (count != 1 || (bool)latch.GetValue(current)) return "{\"ok\":false,\"error\":\"missing-ready-spike\"}";
		var copy = UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<GameObject>("bandage"), target, Quaternion.identity);
		try {
			var item = copy.GetComponent<Item>();
			var collider = copy.GetComponent<Collider2D>();
			copy.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic;
			item.SetCondition(0.8f);
			var touch = typeof(SpikeStabberScript).GetMethod("OnTriggerEnter2D", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			touch.Invoke(current, new object[] { collider });
			if (collider == null || item.condition != 0.8f || (bool)latch.GetValue(current)) return "{\"ok\":false,\"error\":\"guest-consumed-spike\"}";
		} finally { UnityEngine.Object.Destroy(copy); }
	}
	if (mode == "fire") {
		if (count != 1 || (bool)latch.GetValue(current)) return "{\"ok\":false,\"error\":\"missing-ready-spike\"}";
		current.Stab();
	}
	if (mode == "remove") world.DamageBlock(cell, 1000f, true, false, false);
	var plays = (int)recorder.GetMethod("CountAt", flags).Invoke(null, new object[] { parts[4], target });
	var spent = current != null && (bool)latch.GetValue(current);
	var standing = world.GetBlock(cell) != 0;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, site, count, spent, standing, plays });
}))()
