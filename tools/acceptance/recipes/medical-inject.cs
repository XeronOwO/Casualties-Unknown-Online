// recipe: medical-inject
// args: op=n ml=n count=n
// returns: ok, op, ml, count, total, ms, frames, bytes, error
//
// Drives an accepted remote medical operation's incremental ml the way the game's syringe
// minigame does: `IMedicalOperationControl.SendUpdate(operationId, deltaMl)` per increment,
// then `SendEndRequest(operationId, totalMl)`. The START is not staged here — the row makes it
// with the player's own release gesture (`remote-medical-release`), and this recipe only
// supplies the increments the minigame would send. The effect is the target's own client
// running the game's native `WaterContainerItem.Inject`.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	if (services == null) { return "{\"ok\":false,\"error\":\"no-services\"}"; }
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.IMedicalOperationControl))
		as CasualtiesUnknownOnline.Runtime.Session.PlayerInteraction.IMedicalOperationControl;
	if (control == null) { return "{\"ok\":false,\"error\":\"no-medical-operations\"}"; }
	var op = (ulong){{n:op}};
	var ml = (float){{n:ml}};
	var count = {{n:count}};
	if (op <= 0) { return "{\"ok\":false,\"error\":\"bad-operation\",\"detail\":\"the operation id is not known\"}"; }
	if (ml <= 0f) { return "{\"ok\":false,\"error\":\"bad-ml\",\"detail\":\"ml must be positive\"}"; }
	if (count <= 0 || count > 60) { return "{\"ok\":false,\"error\":\"bad-count\",\"detail\":\"count must be 1..60\"}"; }
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
	var traffic = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic.NetworkTrafficMonitor));
	object Read(object obj, string field) => obj.GetType().GetProperty(field, flags).GetValue(obj);
	var before = Read(traffic, "CurrentWindow");
	var clock = System.Diagnostics.Stopwatch.StartNew();
	for (var i = 0; i < count; i++) { control.SendUpdate(op, ml); }
	var total = ml * count;
	control.SendEndRequest(op, total);
	clock.Stop();
	var after = Read(traffic, "CurrentWindow");
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, op, ml, count, total, ms = clock.Elapsed.TotalMilliseconds,
		frames = (int)Read(after, "SendCount") - (int)Read(before, "SendCount"), bytes = (long)Read(after, "SendBytes") - (long)Read(before, "SendBytes") });
}))()
