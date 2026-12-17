// recipe: enemy-scene-identities
// args: none
// returns: ok, count, animals (host network identity, local instance, native prefab and position)
// Enumerate the native scene first so a missing body or an extra copy is visible.
((System.Func<string>)(() => {
	if (PlayerCamera.main == null || PlayerCamera.main.body == null) { return "{\"ok\":false,\"error\":\"no-local-body\"}"; }
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
	var sync = domains.GetType().GetField("EnemySync", flags).GetValue(domains);
	var idOf = sync.GetType().GetMethod("TryGetHostEnemyId", flags);
	var animals = new System.Collections.Generic.List<object>();
	foreach (var animal in UnityEngine.Object.FindObjectsByType<BuildingEntity>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None)) {
		if (animal == null || !animal.animal) { continue; }
		var args = new object[] { animal, null };
		var id = (bool)idOf.Invoke(sync, args) ? args[1].ToString() : "";
		var position = animal.transform.position;
		animals.Add(new { id, iid = animal.GetInstanceID(), prefab = animal.id, x = position.x, y = position.y });
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, count = animals.Count, animals });
}))()
