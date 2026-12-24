// recipe: enemy-retained
// args: mode=s id=s
// serves: direct-encounters 15a
// returns: ok, id, frame, bound, instance, native, published, health, count
// A protected native damage pass latches destruction without removing the body.
// Further damage can then leave a negative reading until a real scene change.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var id = {{s:id}};
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var enemies = (CasualtiesUnknownOnline.Runtime.Session.EntitySync.EnemySyncService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.EnemySyncService));
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
	var sync = domains.GetType().GetField("EnemySync", flags).GetValue(domains);
	var idOf = sync.GetType().GetMethod("TryGetHostEnemyId", flags);
	var body = PlayerCamera.main != null ? PlayerCamera.main.body : null;
	if (body == null || (mode != "read" && session.Role != CasualtiesUnknownOnline.Runtime.Session.SessionRole.Host)) {
		return "{\"ok\":false,\"error\":\"wrong-role-or-no-body\"}";
	}
	BuildingEntity match = null;
	foreach (var animal in UnityEngine.Object.FindObjectsByType<BuildingEntity>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) {
		if (animal == null || !animal.animal || animal.id != "shadecrawler") continue;
		var args = new object[] { animal, null };
		if (!(bool)idOf.Invoke(sync, args)) continue;
		var key = args[1].ToString();
		if (mode == "stage") {
			if (animal.health < 60f || animal.indestructible ||
				UnityEngine.Vector2.Distance(animal.transform.position, body.transform.position) < 45f ||
				animal.GetComponent("CasualtiesUnknownOnline.GameAdapter.World.RuntimeEntityCreation") != null) continue;
			id = key;
		} else if (key != id) continue;
		match = animal;
		break;
	}
	if (match != null && mode == "stage") {
		match.indestructible = true;
		try { match.health = -1f; }
		finally { match.indestructible = false; }
		match.health -= 12f;
	}
	if (match != null && mode == "damage") match.health -= 30f;
	if (match != null && mode == "break" && match.health == 0f) match.health -= 1f;
	var count = 0;
	var published = false;
	var health = -1f;
	foreach (var row in enemies.Enemies) {
		count++;
		if (row.EntityId.ToString() != id) continue;
		health = row.Health;
		published = true;
	}
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, id, frame = UnityEngine.Time.frameCount, bound = match != null,
		instance = match == null ? 0 : match.GetInstanceID(), native = match == null ? 0f : match.health,
		published, health, count
	});
}))()
