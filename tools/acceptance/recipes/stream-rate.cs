// recipe: stream-rate
// args: none
// Read the adaptive player-state cadence without changing it.
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var session = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.SessionService))
		as CasualtiesUnknownOnline.Runtime.Session.SessionService;
	var entities = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.EntitySync.EntitySyncService))
		as CasualtiesUnknownOnline.Runtime.Session.EntitySync.EntitySyncService;
	var rates = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamRateService))
		as CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamRateService;
	if (session == null || entities == null || rates == null) return "{\"ok\":false}";
	var guest = session.Role == CasualtiesUnknownOnline.Runtime.Session.SessionRole.Guest;
	var peer = guest ? session.HostSteamId : System.Linq.Enumerable.Single(entities.RemotePlayers).SteamId;
	var stream = guest ? CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamId.PlayerStateReport
		: CasualtiesUnknownOnline.Runtime.Session.AdaptiveSync.AdaptiveStreamId.PlayerStateBroadcast;
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, role=session.Role.ToString(),
		peer=peer.ToString("X"), stream=stream.ToString(), hertz=rates.GetEffectiveHz(stream, peer),
		intervalMs=rates.GetSendIntervalMs(stream, peer), peers=entities.RemotePlayers.Count });
}))()
