// recipe: fingerprint-cells
// args: count=n minOffset=n radius=n
// returns: ok, count, bodyX, bodyY, cells, error
//
// Finds terrain beside the body. The result uses world coordinates for aiming
// and placement. All game table queries use the native world-to-grid mapping.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (world == null || body == null) { return "{\"ok\":false,\"error\":\"no-local-world\"}"; }
	var count = (int){{n:count}};
	var minimum = (int){{n:minOffset}};
	var radius = (int){{n:radius}};
	var at = body.transform.position;
	var bodyX = Mathf.FloorToInt(at.x);
	var bodyY = Mathf.FloorToInt(at.y);
	var candidates = new System.Collections.Generic.List<Vector2Int>();
	for (var dy = -radius; dy <= radius; dy++) {
		for (var dx = -radius; dx <= radius; dx++) {
			if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) >= minimum) {
				candidates.Add(new Vector2Int(dx, dy));
			}
		}
	}
	candidates.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));

	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var results = new System.Collections.Generic.List<string>();
	for (var i = 0; i < candidates.Count && results.Count < count; i++) {
		var x = bodyX + candidates[i].x;
		var y = bodyY + candidates[i].y;
		var cell = world.WorldToBlockPos(new Vector2(x + 0.5f, y + 0.5f));
		if (cell.x < 0 || cell.y < 0 || cell.x >= world.width || cell.y >= world.height) { continue; }
		var block = world.GetBlock(cell);
		if (block == 0 || world.GetBlockInfo(block).health > 1000f) { continue; }
		results.Add("{\"x\":" + x.ToString(inv) + ",\"y\":" + y.ToString(inv) + ",\"block\":" + block.ToString(inv) + "}");
	}
	return "{\"ok\":true,\"count\":" + results.Count.ToString(inv)
		+ ",\"bodyX\":" + bodyX.ToString(inv) + ",\"bodyY\":" + bodyY.ToString(inv)
		+ ",\"cells\":[" + string.Join(",", results) + "]}";
}))()
