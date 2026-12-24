// recipe: stream-cadence
// args: mode=s
// matrix runs the same four workloads at 10, 20, 30 and 60 Hz on a dedicated pair.
// Each client reports what it actually received. No real input or persistent config writes.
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
	var rows = domain.GetData(key) as System.Collections.Generic.List<System.Collections.Generic.Dictionary<string,int>>;
	var receiver = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.PacketReceiver))
		as CasualtiesUnknownOnline.Runtime.Session.PacketReceiver;
	if (!camera || !camera.body || !WorldGeneration.world || players == null || session == null ||
		receiver == null || rates == null || world == null || players.RemotePlayers.Count != 1)
		return "{\"ok\":false,\"error\":\"not-a-pair\"}";
	var guest = session.Role == CasualtiesUnknownOnline.Runtime.Session.SessionRole.Guest;
	var peer = guest ? session.HostSteamId : players.RemotePlayers[0].SteamId;
	var stream = guest ? CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamId.PlayerStateReport
		: CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamId.PlayerStateBroadcast;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic;
	const System.Reflection.BindingFlags members = flags | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
	var traffic = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic.NetworkTrafficMonitor));
	object Property(object source, string name) => source.GetType().GetProperty(name, members).GetValue(source);
	long Start(object window) => (long)Property(window, "StartMs");
	int Sent(object window, CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType kind, string field) {
		var counters = (System.Collections.IDictionary)Property(window, "SendByPayloadType");
		return counters.Contains(kind) ? System.Convert.ToInt32(Property(counters[kind], field)) : 0;
	}
	var monitor = rates.GetType().GetField("_stateStreamOptions", flags | System.Reflection.BindingFlags.Instance).GetValue(rates);
	var options = (CasualtiesUnknownOnline.Runtime.Configuration.StateStreamOptions)monitor.GetType().GetProperty("CurrentValue").GetValue(monitor);
	if (mode == "stop") {
		domain.SetData(key, null);
	} else if (mode == "matrix") {
		rows = new System.Collections.Generic.List<System.Collections.Generic.Dictionary<string,int>>();
		domain.SetData(key, rows);
		var clock = new System.Diagnostics.Stopwatch();
		var original = options.StateStreamHz;
		var level = WorldGeneration.world;
		var row = new System.Collections.Generic.Dictionary<string,int>();
		var frames = new System.Collections.Generic.List<int>();
		var states = new System.Collections.Generic.List<int>();
		var regions = new System.Collections.Generic.List<int>();
		Vector3? restorePosition = null;
		int lastX = int.MinValue;
		int lastY = int.MinValue;
		void Count(string name, int bytes) {
			row[name]++;
			row[name + "Bytes"] += bytes;
		}
		void State(CasualtiesUnknownOnline.Runtime.Session.EntitySync.PlayerEntity p) {
			states.Add((int)clock.ElapsedMilliseconds);
		}
		void Region(CasualtiesUnknownOnline.Runtime.Protocol.Messages.FluidRegionMsg msg) {
			regions.Add((int)clock.ElapsedMilliseconds);
			// Geometry can identify a shifted 128x112 rectangle, never its reason for being sent.
			if (msg.Width == 128 && msg.Height == 112) {
				if (lastX != int.MinValue && (msg.OriginX != lastX || msg.OriginY != lastY)) row["moved"]++;
				lastX = msg.OriginX;
				lastY = msg.OriginY;
			}
		}
		void Received(ulong sender, byte[] bytes) {
			if (sender != peer || bytes.Length == 0) return;
			var type = (CasualtiesUnknownOnline.Runtime.Protocol.NetMsg)bytes[0];
			if (type == CasualtiesUnknownOnline.Runtime.Protocol.NetMsg.FluidRegion) {
				Count("region", bytes.Length);
			} else if (type == CasualtiesUnknownOnline.Runtime.Protocol.NetMsg.KernelEnvelope) {
				var message = CasualtiesUnknownOnline.Runtime.Protocol.NetPacket.DecodePayload<CasualtiesUnknownOnline.Protocol.Wire.ProtocolFrame>(bytes);
				if (message.StateStream == null) return;
				switch (message.StateStream.Header.PayloadType) {
					case CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType.PlayerStateStream: Count("player", bytes.Length); break;
					case CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType.EnemyStateStream: Count("enemy", bytes.Length); break;
					case CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType.StateStream: Count("items", bytes.Length); break;
					case CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType.ItemSnapshotStream: Count("snapshot", bytes.Length); break;
				}
			}
		}
		void Summarize(string name, System.Collections.Generic.List<int> times) {
			row[name + "Count"] = times.Count;
			var gaps = new System.Collections.Generic.List<int>();
			for (int i = 1; i < times.Count; i++) gaps.Add(times[i] - times[i - 1]);
			gaps.Sort();
			row[name + "P95"] = gaps.Count == 0 ? 0 : gaps[(gaps.Count * 95 - 1) / 100];
			row[name + "Max"] = gaps.Count == 0 ? 0 : gaps[gaps.Count - 1];
			row[name + "Span"] = times.Count < 2 ? 0 : times[times.Count - 1] - times[0];
		}
		void SentDeltas(object before, object after, string name, CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType kind) {
			var completed = Start(after) == Start(before) ? null : Property(traffic, "LastCompletedWindow");
			foreach (var field in new[]{"Count","Bytes","FailedCount"}) {
				var total = Sent(after, kind, field) - Sent(before, kind, field);
				if (completed != null && Start(completed) == Start(before)) total += Sent(completed, kind, field);
				row[name + (field == "Count" ? "" : field)] = total;
			}
		}
		System.Collections.IEnumerator Observe() {
			players.StateReceived += State;
			world.FluidRegionReceived += Region;
			receiver.MessageArrived += Received;
			try {
				foreach (var workload in new[]{"idle", "walk", "small", "large"}) {
					foreach (var hz in new[]{10, 20, 30, 60}) {
						options.StateStreamHz = hz;
						row = new System.Collections.Generic.Dictionary<string,int>();
						foreach (var family in new[]{"player","enemy","items","snapshot","region","full","diff"}) {
							row[family] = 0;
							row[family + "Bytes"] = 0;
						}
						row["hz"] = hz;
						row["load"] = workload == "idle" ? 0 : workload == "walk" ? 1 : workload == "small" ? 2 : 3;
						row["moved"] = 0;
						row["writes"] = 0;
						row["minRate"] = 60;
						row["maxRate"] = 0;
						var start = camera.body.transform.position;
						var startX = start.x;
						var before = Property(traffic, "CurrentWindow");
						var minX = startX;
						var maxX = startX;
						int sampleAt = 0;
						int fillAt = 0;
						int phase = 0;
						lastX = int.MinValue;
						frames.Clear();
						states.Clear();
						regions.Clear();
						clock.Restart();
						while (clock.ElapsedMilliseconds < 5200) {
							if (!camera || !camera.body || domain.GetData(key) != rows || players.RemotePlayers.Count != 1) yield break;
							var ms = (int)clock.ElapsedMilliseconds;
							frames.Add(ms);
							minX = Mathf.Min(minX, camera.body.transform.position.x);
							maxX = Mathf.Max(maxX, camera.body.transform.position.x);
							if (ms >= sampleAt) {
								var actual = rates.GetEffectiveHz(stream, peer);
								row["minRate"] = System.Math.Min(row["minRate"], actual);
								row["maxRate"] = System.Math.Max(row["maxRate"], actual);
								sampleAt = ms + 500;
							}
							if (workload == "walk" && guest) {
								// A repeatable viewport path. Native walking alone ran into terrain
								// and then hardly moved in the higher-rate windows.
								restorePosition = start;
								camera.body.transform.position = start + Vector3.right * (2.25f * Mathf.Sin(ms * 0.007f));
							}
							if (!guest && row["load"] >= 2 && level && FluidManager.main && ms >= fillAt) {
								var remote = players.RemotePlayers[0].Position;
								var origin = level.WorldToBlockPos(new Vector2(remote.X, remote.Y));
								var width = workload == "small" ? 5 : 44;
								var height = workload == "small" ? 4 : 30;
								fillAt = ms + 80;
								phase++;
								for (int dx = 0; dx < width; dx++) {
									for (int dy = 0; dy < height; dy++) {
										var x = origin.x + 6 + dx;
										var y = origin.y - 5 - dy;
										if (x < 2 || x >= level.width - 1 || y < 2 || y >= level.height - 1 ||
											level.GetBlock(new Vector2Int(x, y)) != 0) continue;
										FluidManager.main.fluid[x,y] = (byte)((dx + dy + phase) % 2);
										row["writes"]++;
									}
								}
							}
							yield return null;
						}
						if (restorePosition.HasValue && camera && camera.body) {
							camera.body.transform.position = restorePosition.Value;
							restorePosition = null;
						}
						row["duration"] = (int)clock.ElapsedMilliseconds;
						var after = Property(traffic, "CurrentWindow");
						SentDeltas(before, after, "full", CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType.FluidRegionFull);
						SentDeltas(before, after, "diff", CasualtiesUnknownOnline.Protocol.Wire.WirePayloadType.FluidRegionDiff);
						row["x100"] = (int)((maxX - minX) * 100f);
						Summarize("frames", frames);
						Summarize("states", states);
						Summarize("fluid", regions);
						rows.Add(row);
					}
				}
			} finally {
				players.StateReceived -= State;
				world.FluidRegionReceived -= Region;
				receiver.MessageArrived -= Received;
				options.StateStreamHz = original;
				if (restorePosition.HasValue && camera && camera.body) camera.body.transform.position = restorePosition.Value;
			}
		}
		camera.StartCoroutine(Observe());
	} else if (mode != "read") return "{\"ok\":false,\"error\":\"bad-mode\"}";
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true, guest, ceiling=options.StateStreamHz, effective=rates.GetEffectiveHz(stream, peer), count=rows == null ? 0 : rows.Count, rows});
}))()
