// recipe: craft-pod
// args: mode=s
// serves: casualtiescraft-integration
// returns: ok, depth, pods, selected, seen, x, y, heat, shower, buildings, supplies, notes, error
// Compare the host's selected pod with the actual scene on each endpoint.
((System.Func<string>)(() => {
	var world = WorldGeneration.world;
	if (world == null || !world.worldExists || world.generatingWorld) return "{\"ok\":false,\"error\":\"world-busy\"}";
	var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;
	System.Type bindings = null;
	foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies()) {
		if (assembly.GetName().Name == "CasualtiesCraft") bindings = assembly.GetType("CasualtiesCraft.GameBindings");
	}
	if (bindings == null) return "{\"ok\":false,\"error\":\"no-mod\"}";
	var mod = bindings.GetProperty("Active", flags).GetValue(null);
	if (mod == null) return "{\"ok\":false,\"error\":\"inactive\"}";
	var special = mod.GetType().GetProperty("Pod",flags).GetValue(mod);
	var selected = (LifepodController)special.GetType().GetField("_pod",flags).GetValue(special);
	var seen = (bool)special.GetType().GetField("_seen",flags).GetValue(special);
	UnityEngine.Vector2 center = selected == null ? UnityEngine.Vector2.zero : (UnityEngine.Vector2)selected.transform.position;
	if ({{s:mode}} == "heat" && selected != null && PlayerCamera.main != null && PlayerCamera.main.body != null
		&& UnityEngine.Vector2.Distance(center, PlayerCamera.main.body.transform.position) < 10f) {
		foreach (var button in UnityEngine.Object.FindObjectsOfType<LifepodButton>()) {
			if (button.controller == selected && button.type == 0) { button.OnUse(); break; }
		}
	}
	var buildings = new System.Collections.Generic.List<string>();
	var supplies = new System.Collections.Generic.List<string>();
	foreach (var building in UnityEngine.Object.FindObjectsOfType<BuildingEntity>()) {
		if (building == null || UnityEngine.Vector2.Distance(center, building.transform.position) > 20) continue;
		buildings.Add(building.id);
	}
	foreach (var vessel in UnityEngine.Object.FindObjectsOfType<WaterContainerItem>()) {
		if (vessel == null || UnityEngine.Vector2.Distance(center, vessel.transform.position) > 20) continue;
		var item = vessel.GetComponent<Item>();
		if (item == null || (item.id != "transparentsyringe" && item.id != "quantitativeinjector")) continue;
		foreach (var liquid in vessel.stack) supplies.Add(item.id + "/" + liquid.liquidId + "/" + liquid.amount);
	}
	var notes = new System.Collections.Generic.List<int>();
	foreach (var pool in Locale.currentLang.notes) notes.Add(pool == null ? 0 : pool.Count);
	var pods = UnityEngine.Object.FindObjectsOfType<LifepodController>().Length;
	return System.Text.Json.JsonSerializer.Serialize(new { ok=true, depth=world.biomeDepth, pods, selected=selected!=null, seen,
		x=center.x, y=center.y, heat=selected == null ? -1 : selected.heatState, shower=selected != null && selected.shower.activated,
		buildings, supplies, notes });
}))()
