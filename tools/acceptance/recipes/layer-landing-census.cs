// recipe: layer-landing-census
// args: firstDistance=n lastDistance=n
// returns: ok, depth, firstDistance, lastDistance, boundaryY, samples, surfaceHits, clearCenters, supported, candidate
//
// Read-only mirror of LayerArrival's supported-floor test over one Manhattan
// distance band. This separates a search-radius miss from a terrain/support miss.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (!world || PlayerCamera.main == null || !PlayerCamera.main.body) { return "{\"ok\":false,\"error\":\"no-world-or-body\"}"; }
	var body = PlayerCamera.main.body;
	var originalSize = typeof(Body).GetField("origColSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
	if (originalSize == null) { return "{\"ok\":false,\"error\":\"no-original-collider-size\"}"; }
	var footprint = (UnityEngine.Vector2)originalSize.GetValue(body);
	var edge = body.col.edgeRadius;
	foreach (var name in new [] { "Experiment", "Milky", "Dune" }) {
		var prefab = Resources.Load<GameObject>("Special/Characters/" + name);
		var template = prefab ? prefab.GetComponentInChildren<Body>(true) : null;
		var box = template ? template.GetComponent<BoxCollider2D>() : null;
		if (box) { footprint = UnityEngine.Vector2.Max(footprint, box.size); edge = UnityEngine.Mathf.Max(edge, box.edgeRadius); }
	}
	var mask = UnityEngine.LayerMask.GetMask("Ground");
	var halfHeight = (int)world.halfHeight;
	var y = halfHeight;
	while (y > -halfHeight && UnityEngine.Physics2D.OverlapBox(UnityEngine.Vector2.up * y, footprint, 0f, mask)) { y--; }
	while (y > -halfHeight && !UnityEngine.Physics2D.OverlapBox(UnityEngine.Vector2.up * y, footprint, 0f, mask)) { y--; }
	var boundaryY = y;
	var firstDistance = {{n:firstDistance}};
	var lastDistance = {{n:lastDistance}};
	var samples = 0;
	var surfaceHits = 0;
	var clearCenters = 0;
	var supported = 0;
	var candidateX = 0;
	var candidateRow = 0;
	var candidateDistance = 0;
	var candidateFeet = 0f;
	var found = false;
	if (boundaryY > -halfHeight && firstDistance >= 0 && lastDistance >= firstDistance && lastDistance - firstDistance <= 12) {
		for (var distance = firstDistance; distance <= lastDistance && !found; distance++) {
			for (var dy = 0; dy <= distance && !found; dy++) {
				var dx = distance - dy;
				var upperRow = boundaryY + 1 + dy;
				found = Probe(dx, upperRow, distance);
				if (!found && dy != 0) { found = Probe(dx, boundaryY + 1 - dy, distance); }
				if (!found && dx != 0) {
					found = Probe(-dx, upperRow, distance);
					if (!found && dy != 0) { found = Probe(-dx, boundaryY + 1 - dy, distance); }
				}
			}
		}
	}
	var candidate = found ? new { x = candidateX, row = candidateRow, distance = candidateDistance, feet = candidateFeet } : null;
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, depth = world.biomeDepth, firstDistance, lastDistance, boundaryY, samples, surfaceHits, clearCenters, supported, candidate });

	bool Probe(int x, int row, int distance) {
		samples++;
		var half = footprint.y * 0.5f;
		var radius = footprint.x * 0.5f;
		var hit = UnityEngine.Physics2D.Raycast(new UnityEngine.Vector2(x, row), UnityEngine.Vector2.down, half + 1.05f, mask);
		if (!hit) { return false; }
		surfaceHits++;
		if (hit.distance < half - 0.05f || hit.normal.y < 0.9f) { return false; }
		var center = new UnityEngine.Vector2(x, hit.point.y + half + edge + 0.02f);
		if (UnityEngine.Physics2D.OverlapBox(center, footprint + UnityEngine.Vector2.one * (2 * edge), 0f, mask)) { return false; }
		clearCenters++;
		var side = UnityEngine.Vector2.right * (radius * 0.85f);
		var left = UnityEngine.Physics2D.Raycast(center - side, UnityEngine.Vector2.down, half + edge + 0.2f, mask);
		var right = UnityEngine.Physics2D.Raycast(center + side, UnityEngine.Vector2.down, half + edge + 0.2f, mask);
		if (!left || !right) { return false; }
		supported++;
		candidateX = x;
		candidateRow = row;
		candidateDistance = distance;
		candidateFeet = hit.point.y;
		return true;
	}
}))()
