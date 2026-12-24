// recipe: positionless-continue
// args: world=s backup=s
// serves: layer-arrival-positionless-continue
// returns: ok, world
((System.Func<string>)(() => {
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var repository = (CasualtiesUnknownOnline.Runtime.Persistence.WorldRepository)services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Persistence.WorldRepository));
	var world = CasualtiesUnknownOnline.Acceptance.PositionlessContinueFixture.Prepare(repository, {{s:world}}, {{s:backup}});
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, world });
}))()
