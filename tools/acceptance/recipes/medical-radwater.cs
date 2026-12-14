// recipe: medical-radwater
// args: mode=s
// serves: medical-injection
// returns: ok, ready, id, native, judged, error
// Fill only the staged empty syringe. The operator's inventory report and the real operation own the kernel state.
((System.Func<string>)(() => {
	var body = PlayerCamera.main == null ? null : PlayerCamera.main.body;
	if (body == null) return "{\"ok\":false,\"error\":\"no-body\"}";
	Item syringe = null;
	foreach (var candidate in body.GetSurfaceInventoryItems()) {
		if (candidate != null && candidate.id == "syringe") { syringe = candidate; break; }
	}
	if (syringe == null) return "{\"ok\":false,\"error\":\"no-syringe\"}";
	var stamp = syringe.GetComponent<CasualtiesUnknownOnline.GameAdapter.Items.ItemInstanceId>();
	if (stamp == null || stamp.Id == 0) return "{\"ok\":true,\"ready\":false}";
	var id = stamp.Id;
	var water = syringe.GetComponent<WaterContainerItem>();
	var items = (CasualtiesUnknownOnline.Runtime.Session.Items.IItemControl)CasualtiesUnknownOnline.Runtime.CuoBootstrap.Services.GetService(typeof(CasualtiesUnknownOnline.Runtime.Session.Items.IItemControl));
	if ({{s:mode}} == "fill") {
		water.DrainAll();
		water.AddLiquid("radwater", 20f);
		items.ArmCarriedInventoryRegistration("medical-injection filled syringe");
	}
	var row = items.FindJudgedItem(id);
	var judged = 0f;
	if (row.HasValue) {
		foreach (var stack in row.Value.Data.Liquids) if (stack.LiquidId == "radwater") judged += stack.Amount;
	}
	return System.Text.Json.JsonSerializer.Serialize(new { ok = true, ready = row.HasValue, id = id.ToString(), native = water.CurrentTotal, judged });
}))()
