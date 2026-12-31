// recipe: block-place-hit
// args: x=n y=n mode=s
// serves: block-sync
// Place and strike in one client update. No incoming reply can intervene.
((System.Func<string>)(() => {
	var level = WorldGeneration.world;
	if (!level) return "{\"ok\":false,\"error\":\"no-world\"}";
	var cell = new Vector2Int((int)({{n:x}}), (int)({{n:y}}));
	var mode = {{s:mode}};
	var services = CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services;
	var control = services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl))
		as CasualtiesUnknownOnline.Runtime.Session.World.IWorldControl;
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var reports = control.BlockReports;
	var recovery = reports.GetType().GetProperty("GuestReports",flags).GetValue(reports);
	var method = recovery.GetType().GetMethod("IsBlockPending",flags);
	bool Pending() => (bool)method.Invoke(recovery,new object[]{cell.x,cell.y});
	if (mode=="place")
	{
		if (level.GetBlock(cell)!=0 || Pending()) return "{\"ok\":false,\"error\":\"cell-not-ready\"}";
		level.SetBlock(cell,1);
		level.DamageBlock(cell,5f,true,false,false);
	}
	else if (mode=="hit")
	{
		if (level.GetBlock(cell)!=1 || Pending()) return "{\"ok\":false,\"error\":\"placement-not-confirmed\"}";
		level.DamageBlock(cell,5f,true,false,false);
	}
	var row = level.GetBlockDamage(cell);
	return System.Text.Json.JsonSerializer.Serialize(new {ok=true,pending=Pending(),block=level.GetBlock(cell),damage=row!=null?row.damage:0f});
}))()
