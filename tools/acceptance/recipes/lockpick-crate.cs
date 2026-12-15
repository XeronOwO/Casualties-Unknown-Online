// recipe: lockpick-crate
// args: mode=s instance=s key=s
// Follow one native creation across the two scenes, even after its rigidbody moves.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var instance = int.Parse({{s:instance}}, System.Globalization.CultureInfo.InvariantCulture);
	var key = {{s:key}};
	var game = MinigameBase.main;
	if (game == null || game.body == null) { return "{\"ok\":false,\"error\":\"no-body\"}"; }
	if (mode == "stage") {
		if (game.currentMinigame != null) { return "{\"ok\":false,\"error\":\"busy\"}"; }
		var prefab = UnityEngine.Resources.Load<GameObject>("containercrate");
		var position = game.body.transform.position + Vector3.right * 2f;
		var created = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
		var sibling = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
		foreach (var staged in new[] { created, sibling }) {
			var body = staged.GetComponent<Rigidbody2D>();
			if (body != null) { body.constraints = RigidbodyConstraints2D.FreezeAll; }
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, instance = created.GetInstanceID(), sibling = sibling.GetInstanceID() });
	}
	var found = 0;
	var token = "";
	BuildingEntity target = null;
	foreach (var crate in UnityEngine.Object.FindObjectsOfType<Openable>(true)) {
		if (instance != 0 && crate.gameObject.GetInstanceID() != instance) { continue; }
		var marker = crate.GetComponent("CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation");
		if (marker == null) { continue; }
		var type = marker.GetType();
		var identity = type.GetProperty("Id").GetValue(marker) + "/" + type.GetProperty("CellX").GetValue(marker)
			+ "/" + type.GetProperty("CellY").GetValue(marker) + "/" + type.GetProperty("CreatorSteamId").GetValue(marker)
			+ "/" + type.GetProperty("CreationSequence").GetValue(marker);
		if (key.Length > 0 && key != identity) { continue; }
		found++;
		token = identity;
		target = crate.GetComponent<BuildingEntity>();
	}
	if (found != 1 || target == null) { return System.Text.Json.JsonSerializer.Serialize(new { ok = true, found }); }
	if (mode == "offset") {
		var rigid = target.GetComponent<Rigidbody2D>();
		if (rigid != null) { rigid.constraints = RigidbodyConstraints2D.FreezeAll; }
		var position = target.transform.position;
		position.x = int.Parse(key.Split('/')[1], System.Globalization.CultureInfo.InvariantCulture) + 6.5f;
		target.transform.position = position;
		Physics2D.SyncTransforms();
	}
	if (mode == "use") { target.GetComponent<Openable>().OnUse(); }
	var picking = game.currentMinigame as LockpingMinigame;
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, found, key = token, health = target.health, picking = picking != null && picking.toDestroy == target,
		x = target.transform.position.x, y = target.transform.position.y, instance = target.gameObject.GetInstanceID()
	});
}))()
