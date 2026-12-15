// recipe: crate-replay
// args: key=s
// Exercise the member's normal snapshot receiver with the same live creation. No network or disk writes.
((System.Func<string>)(() => {
	var parts = {{s:key}}.Split('/');
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = (CasualtiesUnknownOnline.Runtime.Session.ISessionControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.ISessionControl));
	var world = (CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl));
	if (session.Role != CasualtiesUnknownOnline.Runtime.Session.SessionRole.Guest || world.CurrentGeneration == null) { return "{\"ok\":false,\"error\":\"no-member-world\"}"; }
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
	var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
	var sync = domains.GetType().GetField("EntitySpawnSync", flags).GetValue(domains);
	var tracked = sync.GetType().GetField("_created", flags).GetValue(sync);
	var count = tracked.GetType().GetProperty("Count", flags | System.Reflection.BindingFlags.Public);
	var snapshot = new CasualtiesUnknownOnline.Runtime.Protocol.Messages.RuntimeEntitySnapshotMsg { Generation = world.CurrentGeneration };
	snapshot.Entries.Add(new CasualtiesUnknownOnline.Runtime.Protocol.Messages.EntitySpawnedMsg {
		Id = parts[0], CreatorSteamId = ulong.Parse(parts[3], inv), CreationSequence = uint.Parse(parts[4], inv),
		Position = new CasualtiesUnknownOnline.Runtime.Protocol.Messages.NetVector2Msg(int.Parse(parts[1], inv) + 0.5f, int.Parse(parts[2], inv) + 0.5f),
		Generation = snapshot.Generation
	});
	var before = (int)count.GetValue(tracked);
	var counter = typeof(System.GC).GetMethod("GetAllocatedBytesForCurrentThread", System.Type.EmptyTypes);
	var allocated = counter == null ? 0L : (long)counter.Invoke(null, null);
	var watch = System.Diagnostics.Stopwatch.StartNew();
	const int repeats = 8;
	for (int i = 0; i < repeats; i++) { world.FireRuntimeEntitySnapshotReceived(session.HostSteamId, snapshot); }
	watch.Stop();
	var bytes = counter == null || allocated == 0L ? -1L : (long)counter.Invoke(null, null) - allocated;
	var after = (int)count.GetValue(tracked);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, before, after, repeats, bytes, ms = watch.Elapsed.TotalMilliseconds });
}))()
