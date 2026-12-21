// recipe: stream-cadence
// args: mode=s
// After 12 s to let both evaluators finish: observe for 14 s, walk with alternating native keys, or
// flow (host only) to add a local plume with the native fluid grid. read: take results.
// A two-member fixture. The counters are receipt times in the game loop, not network transit times.
((System.Func<string>)(() => {
	var mode = {{s:mode}};
	var camera = PlayerCamera.main;
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var players = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.EntitySyncService))
		as CasualtiesUnknownOnline.Runtime.Session.EntitySync.EntitySyncService;
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.SessionService))
		as CasualtiesUnknownOnline.Runtime.Session.SessionService;
	var rates = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamRateService))
		as CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamRateService;
	var world = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl))
		as CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl;
	var domain = System.AppDomain.CurrentDomain;
	const string key = "CUO.acceptance.stream-cadence";
	var rows = domain.GetData(key) as System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<int>>;
	if (mode != "read") {
		if (mode != "observe" && mode != "walk" && mode != "flow") return "{\"ok\":false,\"error\":\"bad-mode\"}";
		if (!camera || !camera.body || players == null || session == null || rates == null || world == null || players.RemotePlayers.Count != 1)
			return "{\"ok\":false,\"error\":\"not-a-pair\"}";
		var guest = session.Role == CasualtiesUnknownOnline.Runtime.Session.SessionRole.Guest;
		var peer = guest ? session.HostSteamId : System.Linq.Enumerable.Single(players.RemotePlayers).SteamId;
		var stream = guest ? CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamId.PlayerStateReport
			: CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamId.PlayerStateBroadcast;
		var input = System.Linq.Enumerable.First(System.Linq.Enumerable.Select(domain.GetAssemblies(),
			a => a.GetType("CasualtiesUnknownOnline.GameAdapter.Acceptance.VirtualInput")), t => t != null);
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
		var down = input.GetMethod("PressKey",flags);
		var up = input.GetMethod("ReleaseKey",flags);
		var left = KeyBinds.GetBind("left");
		var right = KeyBinds.GetBind("right");
		var clock = System.Diagnostics.Stopwatch.StartNew();
		rows = new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<int>>();
		foreach(var name in new[]{"frames","players","pos","fluid","bytes","area","self","rateTimes","rates","done"})
			rows[name] = new System.Collections.Generic.List<int>();
		domain.SetData(key, rows);
		void State(CasualtiesUnknownOnline.Runtime.Session.EntitySync.PlayerEntity p) {
			rows["players"].Add((int)clock.ElapsedMilliseconds);
			if (players.RemotePlayers.Count == 1) rows["pos"].Add((int)(players.RemotePlayers[0].Position.X * 100));
		}
		void Region(CasualtiesUnknownOnline.Runtime.Protocol.Messages.FluidRegionMsg region) {
			rows["fluid"].Add((int)clock.ElapsedMilliseconds);
			rows["bytes"].Add(region.Cells.Length);
			rows["area"].Add(region.Width * region.Height);
		}
		System.Collections.IEnumerator Observe() {
			var held = KeyCode.None;
			while (camera && domain.GetData(key) == rows && clock.ElapsedMilliseconds < 12000) yield return null;
			if (!camera || !camera.body || domain.GetData(key) != rows) yield break;
			var level = WorldGeneration.world;
			var origin = level.WorldToBlockPos(camera.body.transform.position);
			int fillAt = 0;
			int rateAt = 0;
			clock.Restart();
			players.StateReceived += State;
			world.FluidRegionReceived += Region;
			try {
				while (camera && camera.body && domain.GetData(key) == rows && clock.ElapsedMilliseconds < 14000) {
					var ms = (int)clock.ElapsedMilliseconds;
					rows["frames"].Add(ms);
					rows["self"].Add((int)(camera.body.transform.position.x * 100));
					if (ms >= rateAt) {
						rateAt = ms + 1000;
						rows["rateTimes"].Add(ms);
						rows["rates"].Add(rates.GetEffectiveHz(stream, peer));
					}
					if (mode == "flow" && level && FluidManager.main && ms >= fillAt) {
						fillAt = ms + 240;
						for (int x = origin.x + 5; x <= origin.x + 14; x++)
							for (int y = origin.y + 5; y < origin.y + 10; y++)
								if (x > 1 && x < level.width - 1 && y > 1 && y < level.height - 1 &&
									level.GetBlock(new Vector2Int(x,y)) == 0) FluidManager.main.fluid[x,y] = 1;
					}
					if (mode == "walk") {
						var next = ms / 1100 % 2 == 0 ? right : left;
						if (held != next) {
							if (held != KeyCode.None) up.Invoke(null, new object[]{held});
							held = next;
							down.Invoke(null, new object[]{held});
						}
					}
					yield return null;
				}
			} finally {
				players.StateReceived -= State;
				world.FluidRegionReceived -= Region;
				if (held != KeyCode.None) up.Invoke(null, new object[]{held});
				rows["done"].Add((int)clock.ElapsedMilliseconds);
			}
		}
		camera.StartCoroutine(Observe());
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok=rows != null, rows });
}))()
