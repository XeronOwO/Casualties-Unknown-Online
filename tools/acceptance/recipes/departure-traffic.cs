// recipe: departure-traffic
// args: leaving=s staying=s since=s
// Count only real writes on the host, across a possible ten-second window boundary.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var traffic = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic.NetworkTrafficMonitor));
	var session = (CasualtiesUnknownOnline.Runtime.Session.SessionService)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.SessionService));
	var link = (CasualtiesUnknownOnline.Runtime.Networking.IpDirectTransport)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Networking.IpDirectTransport));
	var leaving = ulong.Parse({{s:leaving}});
	var staying = ulong.Parse({{s:staying}});
	var since = {{s:since}};
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
	object Read(object obj, string key) => obj.GetType().GetProperty(key, flags).GetValue(obj);
	var now = Read(traffic, "CurrentWindow");
	var prior = Read(traffic, "LastCompletedWindow");
	string Start(object row) => Read(row, "StartMs").ToString();
	bool crossed = since != "0" && since != Start(now);
	if (crossed && (prior == null || since != Start(prior))) return "{\"ok\":false,\"error\":\"lost-measurement-window\"}";
	int Count(object row, ulong peer, string field) {
		var map = (System.Collections.IDictionary)Read(row, "ByPeer");
		return map.Contains(peer) ? (int)Read(map[peer], field) : 0;
	}
	int Total(ulong peer, string field) => Count(now, peer, field) + (crossed ? Count(prior, peer, field) : 0);
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, start = Start(now), listed = session.Members.Any(m => m.SteamId == leaving),
		open = link.IsConnected(leaving), live = link.IsConnected(staying), goneSent = Total(leaving, "SendCount"),
		goneFailed = Total(leaving, "FailedSendCount"), liveSent = Total(staying, "SendCount"), liveFailed = Total(staying, "FailedSendCount") });
}))()
