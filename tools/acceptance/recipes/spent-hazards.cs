// recipe: spent-hazards
// args: mode=s x=s y=s guest=s
// Use a supported clamp and two nearby nest mounts. The second clamp lost its supporting block.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var inv = System.Globalization.CultureInfo.InvariantCulture;
	var mount = new Vector2(float.Parse({{s:x}}, inv), float.Parse({{s:y}}, inv));
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var world = (CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl));
	var scene = WorldGeneration.world;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var traps = UnityEngine.Object.FindObjectsOfType<BearTrap>(true);
	var activated = typeof(BearTrap).GetField("activated", flags);
	var trap = traps.FirstOrDefault(t => ((Vector2)t.transform.position).Equals(mount));
	if (mode == "select") {
		for (int y = (int)scene.height - 6; y > 1; --y) {
			var block = new Vector2Int((int)scene.width / 2 + 25, y);
			if (scene.GetBlock(block) == 0 || scene.GetBlock(block + Vector2Int.up) != 0) continue;
			mount = scene.BlockToWorldPos(block) + new Vector2(0.125f, 1.5f);
			break;
		}
		if (mount == Vector2.zero) return "{\"ok\":false,\"reason\":\"no ground\"}";
		var adapter = services.GetService(typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter));
		var domains = adapter.GetType().GetField("_domains", flags).GetValue(adapter);
		var layout = domains.GetType().GetField("TrapLayoutApplication", flags).GetValue(domains);
		var entry = new CasualtiesUnknownOnline.Runtime.Protocol.Messages.TrapLayoutEntryMsg {
			X = mount.x, Y = mount.y, PrefabName = "beartrap", Kind = CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.BearTrapClamped
		};
		layout.GetType().GetMethod("Materialize", flags).Invoke(layout, new object[] { entry });
	}
	var site = new Vector2(Mathf.Floor(mount.x) + 0.125f, Mathf.Floor(mount.y) + 4.25f);
	var nearby = site + Vector2.right * 0.125f;
	var lost = new Vector2(8.25f, 0.25f);
	for (int y = (int)scene.height / 2 - 2; y > 0; --y) {
		lost.y = y + 0.25f;
		if (scene.GetBlock(lost - Vector2.up * 1.5f) == 0) break;
	}
	if (mode == "stage") {
		Utils.Create("caveticks", nearby, 0f);
		if (!world.ReportTrapEvent(CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.CaveTicksSpawned, site.x, site.y, 0)
			|| !world.ReportTrapEvent(CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.BearTrapClamped, lost.x, lost.y, 0))
			return "{\"ok\":false,\"reason\":\"checkpoint seed\"}";
	}
	if (mode == "local") {
		Utils.Create("caveticks", site, 0f);
		Utils.Create("caveticks", nearby, 0f);
	}
	if (mode == "clamp" || mode == "release") {
		var type = typeof(CasualtiesUnknownOnline.GameAdapter.GameAdapter).Assembly.GetType("CasualtiesUnknownOnline.GameAdapter.World.TrapStateActions");
		type.GetMethod(mode == "clamp" ? "ApplyBearTrapClamped" : "ApplyBearTrapReleased", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static,
			null, new System.Type[] { typeof(BearTrap) }, null).Invoke(null, new object[] { trap });
		var kind = mode == "clamp" ? CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.BearTrapClamped : CasualtiesUnknownOnline.Runtime.Protocol.EntityEventKind.BearTrapReleased;
		if (!world.SendEntityEvent(new CasualtiesUnknownOnline.Runtime.Protocol.Messages.EntityEventMsg {
			Kind = kind, Generation = world.CurrentGeneration, Position = new CasualtiesUnknownOnline.Runtime.Protocol.Messages.NetVector2Msg(mount.x, mount.y)
		})) return "{\"ok\":false,\"reason\":\"report\"}";
	}
	if (mode == "repair") {
		var fanout = (CasualtiesUnknownOnline.Runtime.Session.World.WorldEntryFanout)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.WorldEntryFanout));
		fanout.SendInSessionRepair(ulong.Parse({{s:guest}}, inv));
	}
	var nests = UnityEngine.Object.FindObjectsOfType<CaveTickSpawner>(true);
	var sibling = nests.Where(n => ((Vector2)n.transform.position).Equals(nearby)).ToArray();
	var live = sibling.Count(n => !(bool)typeof(CaveTickSpawner).GetField("started", flags).GetValue(n));
	return System.Text.Json.JsonSerializer.Serialize(new {
		ok = true, x = mount.x.ToString("R", inv), y = mount.y.ToString("R", inv),
		spent = trap != null && (bool)activated.GetValue(trap),
		closed = trap != null && trap.GetComponent<SpriteRenderer>().sprite == trap.closeSprite,
		free = trap != null && trap.caughtLimb == null, live, siblings = sibling.Length,
		hatched = nests.Count(n => ((Vector2)n.transform.position).Equals(site)),
		lost = traps.Count(t => ((Vector2)t.transform.position).Equals(lost))
	});
}))()
