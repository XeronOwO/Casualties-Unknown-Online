// recipe: enemy-opening
// args: prefab=s id=s
// Announce the first action before the new copy can be streamed and the second once the guest has judged the first.
((System.Func<string>)(() => {
	var prefab = {{s:prefab}};
	var key = {{s:id}};
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
	var sync = domains.GetType().GetField("EnemySync", flags).GetValue(domains);
	var enemies = (CasualtiesUnknownOnline.Runtime.Session.EntitySync.EnemySyncService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.EnemySyncService));
	bool first = key == "new";
	if (prefab != "cavetick" && prefab != "crystalenemy") return "{\"ok\":false}";
	var id = first ? enemies.AllocateEnemyId() : enemies.Enemies.Single(row => row.EntityId.ToString() == key).EntityId;
	if (first) {
		var point = (Vector2)PlayerCamera.main.body.transform.position + new Vector2(prefab == "cavetick" ? 12f : -12f, 1f);
		var animal = Utils.Create(prefab, point, 0f).GetComponent<BuildingEntity>();
		sync.GetType().GetMethod("BindHost", flags).Invoke(sync, new object[] { animal, id });
	}
	if (prefab == "cavetick") {
		enemies.SendEnemyAttack(id, CasualtiesUnknownOnline.Runtime.Protocol.EnemyAttackKind.SpiderChase);
		enemies.SendEnemyAttack(id, CasualtiesUnknownOnline.Runtime.Protocol.EnemyAttackKind.SpiderBite);
	} else {
		enemies.SendEnemyAttack(id, CasualtiesUnknownOnline.Runtime.Protocol.EnemyAttackKind.CrystalLunge);
	}
	var bound = (BuildingEntity)sync.GetType().GetMethod("FindEntityById", flags).Invoke(sync, new object[] { id });
	return System.Text.Json.JsonSerializer.Serialize(new { ok = bound != null, prefab, id = id.ToString(), instance = bound.GetInstanceID() });
}))()
