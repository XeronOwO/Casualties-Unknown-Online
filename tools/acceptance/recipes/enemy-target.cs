// recipe: enemy-target
// args: x=n y=n
// Invoke the patched native Update before the fixture's first physics step. Only the guest
// is near the first sight line. The local overlap is the control for the music branch.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var sync = (CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.IEntitySyncControl));
	if (sync.RemotePlayers.Count != 1 || Time.deltaTime <= 0f) return "{\"ok\":false,\"reason\":\"waiting-for-pair\"}";
	var member = sync.RemotePlayers[0];
	var position = new Vector2(member.Position.X, member.Position.Y);
	if (Vector2.Distance(position, new Vector2((float){{n:x}}, (float){{n:y}})) > 0.1f) return "{\"ok\":false,\"reason\":\"position-not-received\"}";
	var origin = position + Vector2.right * 2.5f;
	var ground = LayerMask.GetMask("Ground");
	for (var i = 0; i < 8 && Physics2D.Linecast(origin, position, ground); i++) {
		origin = position + new Vector2(0.25f, 2.5f - i * 0.3f);
	}
	if (Physics2D.Linecast(origin, position, ground)) return "{\"ok\":false,\"reason\":\"guest-obscured\"}";
	if (Physics2D.OverlapCircle(origin, 3f, LayerMask.GetMask("Body", "Limb")) != null) return "{\"ok\":false,\"reason\":\"local-target-in-range\"}";
	var random = UnityEngine.Random.state;
	var obj = new GameObject("CUO enemy targeting probe");
	var camera = PlayerCamera.main;
	var theme = camera.currentThreatTheme;
	var timer = camera.threatMusicTime;
	try {
		camera.threatMusicTime = 0f;
		obj.transform.position = origin;
		var rb = obj.AddComponent<Rigidbody2D>();
		rb.simulated = false;
		var building = obj.AddComponent<BuildingEntity>();
		building.ignoreBodyOptimize = true;
		building.health = 100f;
		var spider = obj.AddComponent<SpiderHandler>();
		spider.legs = new IKHandle[0];
		spider.attackSounds = new System.Collections.Generic.List<AudioClip> { null };
		spider.seeDistance = 3f;
		spider.aggro = 1f;
		spider.retreatHealth = 10f;
		spider.moveRange = 0f;
		spider.moveWaitTime = new RangeF(3f, 3f);
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
		var type = typeof(SpiderHandler);
		type.GetField("rb", flags).SetValue(spider, rb);
		type.GetField("bld", flags).SetValue(spider, building);
		type.GetField("maxHealth", flags).SetValue(spider, 100f);
		var update = type.GetMethod("Update", flags);
		var initialTime = Time.deltaTime * 0.5f;
		spider.moveTime = initialTime;
		update.Invoke(spider, null);
		var error = Vector2.Distance(spider.target, position);
		var resetTime = spider.moveTime;
		var distantMusic = camera.threatMusicTime;
		building.health = 5f;
		spider.moveTime = initialTime;
		update.Invoke(spider, null);
		var retreat = Vector2.Dot(spider.target - origin, (origin - position).normalized);
		spider.moveTime = 0f;
		spider.target = origin;
		update.Invoke(spider, null);
		var expiredRetreat = Vector2.Dot(spider.target - origin, (origin - position).normalized);
		building.health = 100f;
		obj.transform.position = camera.body.transform.position;
		spider.moveTime = initialTime;
		camera.threatMusicTime = 0f;
		update.Invoke(spider, null);
		var localMusic = camera.threatMusicTime;
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, initialTime, resetTime, error, retreat, expiredRetreat, distantMusic, localMusic });
	} finally {
		camera.currentThreatTheme = theme;
		camera.threatMusicTime = timer;
		obj.SetActive(false);
		UnityEngine.Object.Destroy(obj);
		UnityEngine.Random.state = random;
	}
}))()
