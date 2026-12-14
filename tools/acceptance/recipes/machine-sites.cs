// recipe: machine-sites
// args: none
// serves: machine-continue
// returns: ok, ready, depth, body, x, y, chargerX, chargerY, eaterX, eaterY, distance, error
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (world == null || body == null || !world.worldExists || world.generatingWorld || world.biomeDepth != 2)
		return "{\"ok\":true,\"ready\":false}";
	var here = (UnityEngine.Vector2)body.transform.position;
	var charger = UnityEngine.Vector2.zero;
	var eater = UnityEngine.Vector2.zero;
	var best = float.MaxValue;
	var machines = UnityEngine.Object.FindObjectsOfType<ScrapEaterScript>(true);
	foreach (var station in UnityEngine.Object.FindObjectsOfType<BatteryRecharger>(true)) {
		var p = (UnityEngine.Vector2)station.transform.position;
		foreach (var candidate in machines) {
			var q = (UnityEngine.Vector2)candidate.transform.position;
			var distance = UnityEngine.Vector2.Distance(here, p);
			if (distance >= best || UnityEngine.Vector2.Distance(p, q) > 40f) continue;
			best = distance;
			charger = p;
			eater = q;
		}
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = best < float.MaxValue, depth = (int)world.biomeDepth,
		body = body.GetInstanceID(), x = here.x, y = here.y, chargerX = charger.x, chargerY = charger.y, eaterX = eater.x, eaterY = eater.y, distance = best });
}))()
