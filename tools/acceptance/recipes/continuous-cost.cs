// recipe: continuous-cost
// args: mode=s
// Measure the synchronous cost of repeated use during attack cooldown.
// The observer counts actual snapshot invalidations over the same interval.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var mode = {{s:mode}};
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.continuous-cost";
	if (mode == "listen" || mode == "stop") {
		var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
		var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
		var data = domains.GetType().GetField("CharacterDataSync", flags).GetValue(domains);
		var updates = data.GetType().GetEvent("CloneSnapshotUpdated", flags);
		var callback = domain.GetData(key) as System.Action<ulong>;
		if (callback != null) updates.RemoveEventHandler(data, callback);
		domain.SetData(key, null);
		if (mode == "listen") {
			domain.SetData(key + ".count", 0);
			callback = id => domain.SetData(key + ".count", (int)domain.GetData(key + ".count") + 1);
			updates.AddEventHandler(data, callback);
			domain.SetData(key, callback);
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = true, updates = (int)domain.GetData(key + ".count") });
	}
	var traffic = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic.NetworkTrafficMonitor));
	object Read(object obj, string field) => obj.GetType().GetProperty(field, flags).GetValue(obj);
	var body = PlayerCamera.main.body;
	var item = body.GetItem(body.handSlot);
	if (!item || item.id != "heavydrill") return "{\"ok\":false,\"error\":\"missing-tool\"}";
	var before = Read(traffic, "CurrentWindow");
	var charge = item.condition;
	var prior = body.attackCooldown;
	var clock = new System.Diagnostics.Stopwatch();
	try {
		body.attackCooldown = 0.2f;
		clock.Start();
		for (int i = 0; i < 120; ++i) body.UseItemInHand();
		clock.Stop();
	} finally {
		body.attackCooldown = prior;
	}
	var after = Read(traffic, "CurrentWindow");
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, charge, final = item.condition, calls = 120, ms = clock.Elapsed.TotalMilliseconds,
		frames = (int)Read(after, "SendCount") - (int)Read(before, "SendCount"), bytes = (long)Read(after, "SendBytes") - (long)Read(before, "SendBytes") });
}))()
