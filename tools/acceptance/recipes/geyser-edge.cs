// recipe: geyser-edge
// args: none
// Run the native update against a private top row. Restore before returning to Unity.
((System.Func<string>)(() => {
	const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
	var type = typeof(GeyserScript);
	var bld = type.GetField("bld", flags);
	var vents = UnityEngine.Object.FindObjectsOfType<GeyserScript>(true);
	if (vents.Length == 0) return "{\"ok\":false,\"error\":\"no geyser\"}";
	var vent = vents[0];
	foreach (var candidate in vents) if ((BuildingEntity)bld.GetValue(candidate) != null) { vent = candidate; break; }
	var parent = vent.transform.parent;
	var saved = parent.position;
	var grid = FluidManager.main.fluid;
	var rng = UnityEngine.Random.state;
	var fields = new System.Collections.Generic.Dictionary<System.Reflection.FieldInfo, object>();
	foreach (var field in type.GetFields(flags)) fields.Add(field, field.GetValue(vent));
	try {
		var x = grid.GetLength(0) / 2;
		var y = grid.GetLength(1) - 1;
		var water = new byte[grid.GetLength(0), grid.GetLength(1)];
		FluidManager.main.fluid = water;
		var building = parent.GetComponent<BuildingEntity>();
		bld.SetValue(vent, building);
		type.GetField("lastHp", flags).SetValue(vent, building.health);
		type.GetField("liquidType", flags).SetValue(vent, (byte)2);
		type.GetField("rumbleTime", flags).SetValue(vent, -100f);
		type.GetField("activateTime", flags).SetValue(vent, Time.time);
		type.GetField("origPos", flags).SetValue(vent, WorldGeneration.world.BlockToWorldPos(new Vector2Int(x, y)) - (Vector2)(vent.transform.position - saved));
		var update = type.GetMethod("Update", flags);
		UnityEngine.Random.InitState(12345);
		var writes = 0;
		for (var i = 0; i < 100; i++) {
			water[x,y] = 0;
			update.Invoke(vent, null);
			if (water[x,y] == 2) writes++;
		}
		return System.Text.Json.JsonSerializer.Serialize(new { ok = WorldGeneration.world.WorldToBlockPos(vent.transform.position) == new Vector2Int(x, y), writes });
	} finally {
		FluidManager.main.fluid = grid;
		UnityEngine.Random.state = rng;
		parent.position = saved;
		foreach (var entry in fields) entry.Key.SetValue(vent, entry.Value);
	}
}))()
