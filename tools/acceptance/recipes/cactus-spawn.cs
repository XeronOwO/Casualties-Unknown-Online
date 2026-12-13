// recipe: cactus-spawn
// args: none
// serves: pod-team-wait
// returns: ok, biomeDepth, frame, spawnY, boxWidth, boxHeight, count, inactive, fingerprint, highestY, overlaps, error
// Count inactive scene objects too. Hash sorted round-trip coordinate pairs with duplicates preserved.
// PlaceBody tests the standing box at x=0. Only solid colliders can trigger CactusScript.OnCollisionEnter2D.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (world == null || !world.worldExists || world.generatingWorld || body == null) {
		return "{\"ok\":false,\"error\":\"no-settled-world-body\"}";
	}
	var heights = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
		.GetType("CasualtiesUnknownOnline.GameAdapter.WorldGen.GeneratedTrapHeight");
	var height = heights?.GetMethod("SpawnY", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
		?.Invoke(null, new object[] { body });
	if (!(height is float)) { return "{\"ok\":false,\"error\":\"no-generated-spawn-height\"}"; }
	var spawnY = (float)height;
	var box = typeof(Body).GetField("origColSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
		?.GetValue(body);
	if (!(box is UnityEngine.Vector2)) { return "{\"ok\":false,\"error\":\"no-standing-box\"}"; }
	var size = (UnityEngine.Vector2)box;
	if (size.x <= 0f || size.y <= 0f) { return "{\"ok\":false,\"error\":\"empty-standing-box\"}"; }

	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var positions = new System.Collections.Generic.List<string>();
	var inactive = 0;
	var highestY = float.MinValue;
	foreach (var cactus in UnityEngine.Object.FindObjectsByType<CactusScript>(
		UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) {
		if (cactus == null) { continue; }
		if (!cactus.gameObject.activeInHierarchy) { inactive++; }
		var p = cactus.transform.position;
		positions.Add(p.x.ToString("R", inv) + "," + p.y.ToString("R", inv));
		highestY = System.Math.Max(highestY, p.y);
	}
	positions.Sort(System.StringComparer.Ordinal);
	ulong hash = 14695981039346656037UL;
	foreach (var ch in string.Join(";", positions)) {
		hash = unchecked((hash ^ ch) * 1099511628211UL);
	}

	var overlaps = 0;
	foreach (var hit in UnityEngine.Physics2D.OverlapBoxAll(new UnityEngine.Vector2(0f, spawnY), size, 0f, -1)) {
		if (!hit.isTrigger && hit.GetComponentInParent<CactusScript>() != null) { overlaps++; }
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, biomeDepth = world.biomeDepth, frame = UnityEngine.Time.frameCount,
		spawnY, boxWidth = size.x, boxHeight = size.y, count = positions.Count, inactive,
		fingerprint = hash.ToString("X16", inv), highestY, overlaps });
}))()
