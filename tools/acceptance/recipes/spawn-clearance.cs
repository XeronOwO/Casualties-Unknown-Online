// recipe: spawn-clearance
// args: none
// returns: ok, depth, x, y, cellX, cellY, ground, blocked, candidates
// Compare both characters' original collider footprints against this client's
// actual ground, using the same search direction as Body.PlaceBody.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (!world || PlayerCamera.main == null || !PlayerCamera.main.body) { return "{\"ok\":false}"; }
	var body = PlayerCamera.main.body;
	var mask = UnityEngine.LayerMask.GetMask("Ground");
	var templates = new System.Collections.Generic.List<object>();
	foreach (var name in new [] { "Experiment", "Milky", "Dune" }) {
		var prefab = Resources.Load<GameObject>("Special/Characters/" + name);
		var template = prefab ? prefab.GetComponentInChildren<Body>(true) : null;
		var box = template ? template.GetComponent<BoxCollider2D>() : null;
		templates.Add(new { name, bound = template != null && template.col != null, width = box ? box.size.x : 0f, height = box ? box.size.y : 0f, edge = box ? box.edgeRadius : 0f });
	}
	// A mounted rider is parented to the carrier. Identify the driver on the body itself.
	var remote = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly
		.GetType("CasualtiesUnknownOnline.GameAdapter.Character.RemoteBodyDriver", true);
	var candidates = new System.Collections.Generic.List<object>();
	var field = typeof(Body).GetField("origColSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
	var p = (UnityEngine.Vector2)body.transform.position;
	var cell = world.WorldToBlockPos(p);
	var blocked = UnityEngine.Physics2D.OverlapBox(p, (UnityEngine.Vector2)field.GetValue(body) * 0.98f, 0f, mask);
	foreach (var candidate in UnityEngine.Object.FindObjectsOfType<Body>()) {
		if (candidate != body && !candidate.GetComponent(remote)) { continue; }
		var size = (UnityEngine.Vector2)field.GetValue(candidate);
		if (size.x <= 0f || size.y <= 0f) { continue; }
		var clear = false;
		var height = -9999;
		var bottom = world.biomeDepth == 10;
		for (var step = 0; step < (int)world.height; step++) {
			var y = ((int)world.halfHeight - step) * (bottom ? -1 : 1);
			if (!UnityEngine.Physics2D.OverlapBox(UnityEngine.Vector2.up * y, size, 0f, mask)) {
				clear = true;
				if (bottom) { height = y; break; }
			} else if (clear && !bottom) { height = y; break; }
		}
		candidates.Add(new { character = candidate.charType, width = size.x, height = size.y, originalY = height });
	}
	return System.Text.Json.JsonSerializer.Serialize(new {ok = true, depth = world.biomeDepth, x = p.x, y = p.y, cellX = cell.x, cellY = cell.y, ground = body.grounded, blocked = blocked != null, templates, candidates = candidates});
}))()
